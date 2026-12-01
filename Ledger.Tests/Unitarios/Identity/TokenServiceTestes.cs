using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Ledger.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;

namespace Ledger.Tests.Unitarios.Identity;

public class TokenServiceTestes
{
    private readonly Usuario _usuario = new() { Email = "joao@teste.com" };
    private readonly TokenService _service;

    public TokenServiceTestes()
    {
        var userManager = new Mock<UserManager<Usuario>>(
            Mock.Of<IUserStore<Usuario>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(u => u.GetRolesAsync(_usuario)).ReturnsAsync(["Admin"]);

        var configuracao = new JwtConfiguracao
        {
            Emissor = "emissor-teste",
            Destinatario = "destinatario-teste",
            ExpiracaoEmMinutos = 30,
            Chave = new string('x', 64)
        };
        _service = new TokenService(userManager.Object, Options.Create(configuracao));
    }

    [Fact]
    public async Task TokenCarregaOIdERolesDoUsuario()
    {
        var texto = await _service.GerarTokenJwtAsync(_usuario);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(texto);
        Assert.Contains(token.Claims, c => c.Type == ClaimTypes.NameIdentifier && c.Value == _usuario.Id);
        Assert.Contains(token.Claims, c => c.Type == ClaimTypes.Role && c.Value == "Admin");
    }

    [Fact]
    public async Task TokenTemEmissorDestinatarioEValidadeDaConfiguracao()
    {
        var texto = await _service.GerarTokenJwtAsync(_usuario);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(texto);
        Assert.Equal("emissor-teste", token.Issuer);
        Assert.Equal("destinatario-teste", Assert.Single(token.Audiences));
        Assert.Equal(DateTime.UtcNow.AddMinutes(30), token.ValidTo, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void RefreshTokenEhDiferenteACadaChamada()
    {
        Assert.NotEqual(_service.GerarRefreshToken(), _service.GerarRefreshToken());
    }
}
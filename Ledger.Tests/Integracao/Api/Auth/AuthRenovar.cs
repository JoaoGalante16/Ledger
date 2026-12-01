using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ledger.Application.Dtos.Auth;
using Ledger.Infrastructure.Identity;
using Ledger.Tests.Integracao.Api.Suporte;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Tests.Integracao.Api.Auth;

[Collection(nameof(ApiCollection))]
public class AuthRenovar : IAsyncLifetime
{
    private readonly LedgerWebApplicationFactory _app;
    private readonly HttpClient _client;

    public AuthRenovar(LedgerWebApplicationFactory app)
    {
        _app = app;
        _client = app.CreateClient();
    }

    public async ValueTask InitializeAsync() => await _app.LimparBancoAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<TokenDto> RegistrarELogarAsync()
    {
        var credenciais = new { email = "joao@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao };
        await _client.PostAsJsonAsync("/auth/registrar", credenciais, TestContext.Current.CancellationToken);
        var login = await _client.PostAsJsonAsync("/auth/login", credenciais, TestContext.Current.CancellationToken);
        return (await login.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken))!;
    }

    private Task<HttpResponseMessage> RenovarAsync(string token, string refreshToken) =>
        _client.PostAsJsonAsync("/auth/renovar", new { token, refreshToken }, TestContext.Current.CancellationToken);

    private async Task<string> AlterarUsuarioAsync(Action<Usuario> alterar)
    {
        await using var contexto = _app.CriarContexto();
        var usuario = await contexto.Users.SingleAsync(u => u.Email == "joao@teste.com", TestContext.Current.CancellationToken);
        alterar(usuario);
        await contexto.SaveChangesAsync(TestContext.Current.CancellationToken);
        return usuario.Id;
    }

    // ---- Renovação aceita ----

    [Fact]
    public async Task RenovarDevolveUmParNovoQueFunciona()
    {
        var antigo = await RegistrarELogarAsync();

        var resposta = await RenovarAsync(antigo.Token, antigo.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var novo = await resposta.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken);
        Assert.NotEqual(antigo.RefreshToken, novo!.RefreshToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", novo.Token);
        var contas = await _client.GetAsync("/Conta", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, contas.StatusCode);
    }

    [Fact]
    public async Task TokenVencidoPodeSerRenovado()
    {
        var login = await RegistrarELogarAsync();
        var idUsuario = await AlterarUsuarioAsync(_ => { });
        var vencido = LedgerWebApplicationFactory.CriarTokenJwt(
            LedgerWebApplicationFactory.ChaveJwt, idUsuario, DateTime.UtcNow.AddMinutes(-10));

        var resposta = await RenovarAsync(vencido, login.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    // ---- Renovação recusada ----

    [Fact]
    public async Task RefreshTokenJaUsadoDevolve401()
    {
        var login = await RegistrarELogarAsync();
        await RenovarAsync(login.Token, login.RefreshToken);

        var resposta = await RenovarAsync(login.Token, login.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task RefreshTokenVencidoDevolve401()
    {
        var login = await RegistrarELogarAsync();
        await AlterarUsuarioAsync(u => u.RefreshTokenExpiraEm = DateTime.UtcNow.AddMinutes(-1));

        var resposta = await RenovarAsync(login.Token, login.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task UsuarioSemRefreshTokenDevolve401()
    {
        var login = await RegistrarELogarAsync();
        await AlterarUsuarioAsync(u => u.RefreshTokenHash = null);

        var resposta = await RenovarAsync(login.Token, login.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task TokenAssinadoComOutraChaveDevolve401()
    {
        var login = await RegistrarELogarAsync();
        var idUsuario = await AlterarUsuarioAsync(_ => { });
        var forjado = LedgerWebApplicationFactory.CriarTokenJwt(
            "outra-chave-que-a-api-do-ledger-nao-conhece-0123456789", idUsuario, DateTime.UtcNow.AddMinutes(30));

        var resposta = await RenovarAsync(forjado, login.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}

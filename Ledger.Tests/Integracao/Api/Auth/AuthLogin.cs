using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ledger.Application.Dtos.Auth;
using Ledger.Tests.Integracao.Api.Suporte;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Tests.Integracao.Api.Auth;

[Collection(nameof(ApiCollection))]
public class AuthLogin : IAsyncLifetime
{
    private readonly LedgerWebApplicationFactory _app;

    public AuthLogin(LedgerWebApplicationFactory app)
    {
        _app = app;
    }

    public async ValueTask InitializeAsync() => await _app.LimparBancoAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<HttpClient> ClienteComUsuarioRegistradoAsync()
    {
        var client = _app.CreateClient();
        await client.PostAsJsonAsync("/auth/registrar",
            new { email = "joao@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao },
            TestContext.Current.CancellationToken);
        return client;
    }

    [Fact]
    public async Task LoginComSenhaCertaDevolveToken()
    {
        using var client = await ClienteComUsuarioRegistradoAsync();

        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "joao@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var token = await resposta.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(token);
        Assert.False(string.IsNullOrWhiteSpace(token.Token));
    }

    [Fact]
    public async Task LoginGravaOHashDoRefreshTokenComValidadeNoUsuario()
    {
        using var client = await ClienteComUsuarioRegistradoAsync();

        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "joao@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao },
            TestContext.Current.CancellationToken);

        var token = await resposta.Content.ReadFromJsonAsync<TokenDto>(TestContext.Current.CancellationToken);
        await using var contexto = _app.CriarContexto();
        var usuario = await contexto.Users.SingleAsync(u => u.Email == "joao@teste.com", TestContext.Current.CancellationToken);
        Assert.False(string.IsNullOrWhiteSpace(token!.RefreshToken));
        Assert.False(string.IsNullOrWhiteSpace(usuario.RefreshTokenHash));
        Assert.NotEqual(token.RefreshToken, usuario.RefreshTokenHash);
        Assert.Equal(DateTime.UtcNow.AddMinutes(120), usuario.RefreshTokenExpiraEm!.Value, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task LoginComSenhaErradaDevolve401()
    {
        using var client = await ClienteComUsuarioRegistradoAsync();

        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "joao@teste.com", senha = "SenhaErrada@1" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task LoginComSenhaGiganteDevolve400()
    {
        using var client = await ClienteComUsuarioRegistradoAsync();

        // Barrada na validação do DTO, antes de o Identity calcular o hash
        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "joao@teste.com", senha = new string('a', 101) },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task LoginDeUsuarioInexistenteDevolve401()
    {
        using var client = _app.CreateClient();

        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "ninguem@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task ContaEhBloqueadaDepoisDeCincoSenhasErradas()
    {
        using var client = await ClienteComUsuarioRegistradoAsync();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/auth/login",
                new { email = "joao@teste.com", senha = "SenhaErrada@1" },
                TestContext.Current.CancellationToken);

        var resposta = await client.PostAsJsonAsync("/auth/login",
            new { email = "joao@teste.com", senha = LedgerWebApplicationFactory.SenhaPadrao },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Theory]
    [InlineData("/Conta")]
    [InlineData("/Lancamento")]
    public async Task EndpointProtegidoSemTokenDevolve401(string rota)
    {
        using var client = _app.CreateClient();
        
        var resposta = await client.GetAsync(rota, TestContext.Current.CancellationToken);
        
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task EndpointProtegidoComTokenDevolve200()
    {
        using var client = await _app.CriarClienteAutenticadoAsync("joao@teste.com");
        
        var resposta = await client.GetAsync("/Conta", TestContext.Current.CancellationToken);
        
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task<HttpStatusCode> ChamarContaComTokenAsync(string chave, DateTime expiracao)
    {
        var token = LedgerWebApplicationFactory.CriarTokenJwt(chave, "id-qualquer", expiracao);
        using var client = _app.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
        var resposta = await client.GetAsync("/Conta", TestContext.Current.CancellationToken);
        return resposta.StatusCode;
    }

    [Fact]
    public async Task TokenAssinadoComOutraChaveDevolve401()
    {
        var status = await ChamarContaComTokenAsync("outra-chave-que-a-api-do-ledger-nao-conhece-0123456789",
            DateTime.UtcNow.AddMinutes(30));

        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task TokenVencidoDevolve401()
    {
        var status = await ChamarContaComTokenAsync(LedgerWebApplicationFactory.ChaveJwt,
            DateTime.UtcNow.AddMinutes(-10));

        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }
}

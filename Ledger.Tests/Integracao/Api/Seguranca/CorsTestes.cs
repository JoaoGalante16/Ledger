using System.Net;
using Ledger.Tests.Integracao.Api.Suporte;

namespace Ledger.Tests.Integracao.Api.Seguranca;

[Collection(nameof(ApiCollection))]
public class CorsTestes
{
    private readonly LedgerWebApplicationFactory _app;

    public CorsTestes(LedgerWebApplicationFactory app)
    {
        _app = app;
    }

    private async Task<HttpResponseMessage> PerguntarComoNavegadorAsync(string origem)
    {
        using var client = _app.CreateClient();
        using var pergunta = new HttpRequestMessage(HttpMethod.Options, "/Conta");
        pergunta.Headers.Add("Origin", origem);
        pergunta.Headers.Add("Access-Control-Request-Method", "GET");
        pergunta.Headers.Add("Access-Control-Request-Headers", "authorization");
        return await client.SendAsync(pergunta, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OrigemPermitidaEhLiberada()
    {
        var resposta = await PerguntarComoNavegadorAsync(LedgerWebApplicationFactory.OrigemPermitida);

        Assert.True(resposta.IsSuccessStatusCode);
        Assert.Equal(LedgerWebApplicationFactory.OrigemPermitida,
            Assert.Single(resposta.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task OrigemDesconhecidaNaoEhLiberada()
    {
        var resposta = await PerguntarComoNavegadorAsync("https://site-malicioso.com");

        Assert.False(resposta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task OrigemPermitidaConsegueLerAResposta401()
    {
        using var client = _app.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", LedgerWebApplicationFactory.OrigemPermitida);

        var resposta = await client.GetAsync("/Conta", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.True(resposta.Headers.Contains("Access-Control-Allow-Origin"));
    }
}

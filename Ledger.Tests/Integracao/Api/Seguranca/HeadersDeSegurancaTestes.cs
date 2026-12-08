using System.Net;
using Ledger.Tests.Integracao.Api.Suporte;

namespace Ledger.Tests.Integracao.Api.Seguranca;

[Collection(nameof(ApiCollection))]
public class HeadersDeSegurancaTestes
{
    private readonly LedgerWebApplicationFactory _app;

    public HeadersDeSegurancaTestes(LedgerWebApplicationFactory app)
    {
        _app = app;
    }

    [Fact]
    public async Task RespostaSemLoginTambemTrazOsHeadersDeSeguranca()
    {
        using var client = _app.CreateClient();

        var resposta = await client.GetAsync("/Conta", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal("nosniff", Assert.Single(resposta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(resposta.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(resposta.Headers.GetValues("Referrer-Policy")));
    }
}
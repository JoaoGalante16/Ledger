namespace Ledger.Api.Extensions;

public static class HeadersDeSegurancaExtensions
{
    public static WebApplication UseHeadersDeSeguranca(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.Append("X-Content-Type-Options", "nosniff"); // xss
                context.Response.Headers.Append("X-Frame-Options", "DENY"); // site com Iframe
                context.Response.Headers.Append("Referrer-Policy", "no-referrer"); // esconde de onde o usuario veio
                return Task.CompletedTask;
            });

            await next();
        });

        return app;
    }
}
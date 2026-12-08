namespace Ledger.Api.Extensions;

public static class CorsExtensions
{
    public static IServiceCollection AddCorsDoFront(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddCors(opcoes =>
        {
            var origens = configuration.GetSection("Cors:OrigensPermitidas").Get<string[]>() ?? [];

            opcoes.AddDefaultPolicy(politica => politica
                .WithOrigins(origens)
                .AllowAnyMethod()
                .AllowAnyHeader());
        });

        return services;
    }
}

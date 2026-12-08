using Ledger.Infrastructure.Data.Seeds;

namespace Ledger.Api.Extensions;

public static class SeedExtensions
{
    public static IServiceCollection AddSeeds(this IServiceCollection services)
    {
        services.AddScoped<SeedAdmin>();
        services.AddScoped<SeedContaCaixa>();

        return services;
    }
    
    public static async Task ExecutarSeedsAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();

        var seedAdmin = scope.ServiceProvider.GetRequiredService<SeedAdmin>();
        await seedAdmin.CriarAsync(app.Configuration["AdminEmail"]);

        var seedContaCaixa = scope.ServiceProvider.GetRequiredService<SeedContaCaixa>();
        await seedContaCaixa.CriarAsync();
    }
}

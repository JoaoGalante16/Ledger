using Ledger.Domain.Repositories;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Extensions;

public static class BancoDeDadosExtensions
{
    public static IServiceCollection AddBancoDeDados(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("LedgerConnection");
        services.AddDbContext<LedgerContext>(opts => opts.UseLazyLoadingProxies().UseNpgsql(connectionString));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    public static async Task AplicarMigrationsAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<LedgerContext>();
        await contexto.Database.MigrateAsync();
    }
}

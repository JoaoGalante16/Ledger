using Ledger.Api.Autorizacao;
using Ledger.Application.Interfaces;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;

namespace Ledger.Api.Extensions;

public static class AutenticacaoExtensions
{
    public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityCore<Usuario>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<LedgerContext>()
            .AddSignInManager();

        services.Configure<IdentityOptions>(opcoes =>
        {
            opcoes.Password.RequireNonAlphanumeric = true;
            opcoes.Password.RequireDigit = true;
            opcoes.Password.RequiredLength = 8;
            
            opcoes.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            opcoes.Lockout.MaxFailedAccessAttempts = 5;
        });

        //validar token
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(opcoes =>
        {
            var jwt = configuration.GetSection("Jwt").Get<JwtConfiguracao>()!;
            opcoes.TokenValidationParameters = jwt.CriarParametrosDeValidacao();
        });

        // Políticas
        services.AddAuthorization(opcoes =>
        {
            opcoes.AddPolicy(Politicas.AdministrarLancamentos, politica => politica.RequireRole("Admin"));
        });
        
        services.Configure<JwtConfiguracao>(configuration.GetSection("Jwt"));
        services.AddScoped<TokenService>();
        services.AddScoped<IAutenticacaoService, AutenticacaoService>();

        return services;
    }
}

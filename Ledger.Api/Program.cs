using Ledger.Domain.Repositories;
using Ledger.Api.Autorizacao;
using Ledger.Api.Extensions;
using Ledger.Api.Handlers;
using Ledger.Application.Interfaces;
using Ledger.Application.Profiles;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Data.Seeds;
using Ledger.Infrastructure.Identity;
using Ledger.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Formatting.Compact;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(opcoes => opcoes.AddServerHeader = false);

builder.Host.UseSerilog((context, configuracao) =>
{
    configuracao
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext();

    if (context.HostingEnvironment.IsDevelopment())
        configuracao.WriteTo.Console();
    else
        configuracao.WriteTo.Console(new RenderedCompactJsonFormatter());
});

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Cole o token recebido no login"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var connectionString = builder.Configuration.GetConnectionString("LedgerConnection");
builder.Services.AddDbContext<LedgerContext>(opts => opts.UseLazyLoadingProxies().UseNpgsql(connectionString));

builder.Services.AddIdentityCore<Usuario>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<LedgerContext>()
    .AddSignInManager();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(opcoes =>
{
    var jwt = builder.Configuration.GetSection("Jwt").Get<JwtConfiguracao>()!;
    opcoes.TokenValidationParameters = jwt.CriarParametrosDeValidacao();
});

builder.Services.AddAuthorization(opcoes =>
{
    opcoes.AddPolicy(Politicas.AdministrarLancamentos, politica => politica.RequireRole("Admin"));
});

builder.Services.AddCors(opcoes =>
{
    var origens = builder.Configuration.GetSection("Cors:OrigensPermitidas").Get<string[]>() ?? [];

    opcoes.AddDefaultPolicy(politica => politica
        .WithOrigins(origens)
        .AllowAnyMethod()
        .AllowAnyHeader());
});

builder.Services.AddAutoMapper(cfg => { }, typeof(ContaProfile).Assembly);

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddCasosDeUso();

builder.Services.Configure<JwtConfiguracao>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IAutenticacaoService, AutenticacaoService>();

builder.Services.AddScoped<SeedAdmin>();
builder.Services.AddScoped<SeedContaCaixa>();

var app = builder.Build();

app.UseSerilogRequestLogging(opcoes =>
{
    opcoes.EnrichDiagnosticContext = (diagnostico, httpContext) =>
        diagnostico.Set("IdUsuario", httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier));
});
app.UseExceptionHandler();
app.UseStatusCodePages();

using (var scope = app.Services.CreateScope())
{
    var seedAdmin = scope.ServiceProvider.GetRequiredService<SeedAdmin>();
    await seedAdmin.CriarAsync(builder.Configuration["AdminEmail"]);

    var seedContaCaixa = scope.ServiceProvider.GetRequiredService<SeedContaCaixa>();
    await seedContaCaixa.CriarAsync();
}


if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();


app.Run();


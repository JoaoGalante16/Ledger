using Ledger.Domain.Repositories;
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
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Formatting.Compact;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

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

    opcoes.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Emissor,
        ValidateAudience = true,
        ValidAudience = jwt.Destinatario,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Chave))
    };
});

builder.Services.AddAuthorization();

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

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();


app.Run();


using Ledger.Api.Extensions;
using Ledger.Api.Handlers;
using Ledger.Application.Profiles;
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
builder.Services.AddSwaggerComJwt();

builder.Services.AddBancoDeDados(builder.Configuration);
builder.Services.AddAutenticacaoJwt(builder.Configuration);
builder.Services.AddCorsDoFront(builder.Configuration);

builder.Services.AddAutoMapper(cfg => { }, typeof(ContaProfile).Assembly);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddCasosDeUso();
builder.Services.AddSeeds();

var app = builder.Build();

app.UseHeadersDeSeguranca();

// Uma linha de log por requisicao, com o id do usuário logado
app.UseSerilogRequestLogging(opcoes =>
{
    opcoes.EnrichDiagnosticContext = (diagnostico, httpContext) =>
        diagnostico.Set("IdUsuario", httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier));
});
app.UseExceptionHandler();
app.UseStatusCodePages();

// Cria as tabelas que faltam (as migrations ainda não aplicadas)
await app.AplicarMigrationsAsync();

// Cria o admin e a conta Caixa, se ainda não existirem
await app.ExecutarSeedsAsync();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    // Diz ao navegador para usar sempre HTTPS neste site
    app.UseHsts();
}

app.UseHttpsRedirection();

// O CORS vem antes da autenticação para o front conseguir ler o 401 e renovar o token
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

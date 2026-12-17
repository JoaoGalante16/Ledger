using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Ledger.Application.Dtos.Auth;
using Ledger.Application.Dtos.Contas;
using Ledger.Domain.Constantes;
using Ledger.Domain.Entities;
using Ledger.Domain.Enums;
using Ledger.Domain.ValueObjects;
using Ledger.Infrastructure.Data;
using Ledger.Infrastructure.Data.Seeds;
using Ledger.Infrastructure.Identity;
using Ledger.Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace Ledger.Tests.Integracao.Api.Suporte;

public class LedgerWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder("postgres:16").Build();
    private Respawner _respawner = null!;
    
    public const string SenhaPadrao = "Senha!123";
    public const string OrigemPermitida = "https://front-do-ledger.teste";
    public const string ChaveJwt = "chave-usada-somente-nos-testes-de-integracao-do-ledger";

    public async ValueTask InitializeAsync()
    {
        await _postgresContainer.StartAsync();

        // Sobe a API sem migrar antes: as tabelas precisam ser criadas pelo próprio Program.cs
        using var cliente = CreateClient();

        await using var conexao = new NpgsqlConnection(_postgresContainer.GetConnectionString());
        await conexao.OpenAsync();
        _respawner = await Respawner.CreateAsync(conexao, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory", "AspNetRoles"]
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Chave", ChaveJwt);
        builder.UseSetting("Cors:OrigensPermitidas:0", OrigemPermitida);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<LedgerContext>));
            services.AddDbContext<LedgerContext>(options =>
                options
                    .UseLazyLoadingProxies()
                    .UseNpgsql(_postgresContainer.GetConnectionString()));
        });

        base.ConfigureWebHost(builder);
    }

    public LedgerContext CriarContexto()
    {
        var options = new DbContextOptionsBuilder<LedgerContext>()
            .UseLazyLoadingProxies()
            .UseNpgsql(_postgresContainer.GetConnectionString())
            .Options;

        return new LedgerContext(options);
    }

    public async Task LimparBancoAsync()
    {
        await using var conexao = new NpgsqlConnection(_postgresContainer.GetConnectionString());
        await conexao.OpenAsync();
        await _respawner.ResetAsync(conexao);

        using var scope = Services.CreateScope();
        var seedAdmin = scope.ServiceProvider.GetRequiredService<SeedAdmin>();
        await seedAdmin.CriarAsync(null);

        var seedContaCaixa = scope.ServiceProvider.GetRequiredService<SeedContaCaixa>();
        await seedContaCaixa.CriarAsync();
    }
    
    public async Task<HttpClient> CriarClienteAutenticadoAsync(string email, string senha = SenhaPadrao)
    {
        var client = CreateClient();
        await RegistrarAsync(client, email, senha);
        await LogarAsync(client, email, senha);
        return client;
    }
    
    public async Task<HttpClient> CriarClienteAdminAsync(string email, string senha = SenhaPadrao)
    {
        var client = CreateClient();
        await RegistrarAsync(client, email, senha);
        
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var usuario = await userManager.FindByEmailAsync(email);
        await userManager.AddToRoleAsync(usuario!, "Admin");

        await LogarAsync(client, email, senha);
        return client;
    }

    public async Task<ReadContaDto> CriarContaAsync(HttpClient client, string nome = "Conta corrente")
    {
        var resposta = await client.PostAsJsonAsync("/Conta", new { nome, cpf = "52998224725" },
            TestContext.Current.CancellationToken);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ReadContaDto>(TestContext.Current.CancellationToken))!;
    }
    
    public async Task<Lancamento> DepositarAsync(int numeroConta, decimal valor)
    {
        var cancelamento = TestContext.Current.CancellationToken;
        await using var contexto = CriarContexto();
        var conta = await contexto.Contas.SingleAsync(c => c.Numero == numeroConta, cancelamento);
        var caixa = await contexto.Contas.SingleAsync(c => c.IdUsuario == ContaCaixa.IdUsuario, cancelamento);
        var idTransacao = await new LancamentoRepository(contexto).ProximoIdTransacaoAsync();

        caixa.Debitar(new Valor(valor));
        conta.Creditar(new Valor(valor));

        var daCaixa = NovoDeposito(caixa.Numero, -valor, idTransacao);
        var naConta = NovoDeposito(numeroConta, valor, idTransacao);
        contexto.Lancamentos.AddRange(daCaixa, naConta);
        await contexto.SaveChangesAsync(cancelamento);
        return naConta;
    }

    private static Lancamento NovoDeposito(int numeroConta, decimal valor, int idTransacao) => new()
    {
        IdTransacao = idTransacao,
        NumeroConta = numeroConta,
        Valor = new Valor(valor),
        TipoOperacao = TipoOperacao.Deposito,
        DataTransacao = DateTime.UtcNow,
        DataGravacao = DateTime.UtcNow,
        Descricao = "Depósito inicial"
    };

    public static string CriarTokenJwt(string chave, string idUsuario, DateTime expiracao)
    {
        var credenciais = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken("Ledger.Api", "Ledger.Api",
            [new Claim(ClaimTypes.NameIdentifier, idUsuario)], expires: expiracao, signingCredentials: credenciais);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task RegistrarAsync(HttpClient client, string email, string senha)
    {
        var registro = await client.PostAsJsonAsync("/auth/registrar", new { email, senha },
            TestContext.Current.CancellationToken);
        registro.EnsureSuccessStatusCode();
    }

    private static async Task LogarAsync(HttpClient client, string email, string senha)
    {
        var cancelamento = TestContext.Current.CancellationToken;
        var login = await client.PostAsJsonAsync("/auth/login", new { email, senha }, cancelamento);
        login.EnsureSuccessStatusCode();
        var resposta = await login.Content.ReadFromJsonAsync<TokenDto>(cancelamento);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", resposta!.Token);
    }

    public override async ValueTask DisposeAsync()
    {
        await _postgresContainer.DisposeAsync();
        await base.DisposeAsync();
    }
}

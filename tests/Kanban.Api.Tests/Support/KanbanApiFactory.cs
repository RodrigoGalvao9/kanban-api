using Kanban.Api.Infrastructure;
using Kanban.Database;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Kanban.Api.Tests.Support;

public class KanbanApiFactory : WebApplicationFactory<Program>
{
    private readonly string _ambiente;

    // Cada fábrica tem o seu próprio banco, dentro do Postgres compartilhado dos testes.
    private readonly string _connectionString = PostgresDeTeste.CriarBancoNovo();

    private readonly IReadOnlyDictionary<string, string?>? _configuracaoExtra;

    // configuracaoExtra sobrescreve a configuração padrão dos testes (por exemplo, para apertar os limites de taxa)
    public KanbanApiFactory(string ambiente = "Development", IReadOnlyDictionary<string, string?>? configuracaoExtra = null)
    {
        _ambiente = ambiente;
        _configuracaoExtra = configuracaoExtra;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_ambiente);

        // Os testes compartilham um único "IP" (o servidor de teste não tem cliente), então os limites de taxa
        // ficam altíssimos por padrão: só os testes de limitação os apertam, pela configuracaoExtra.
        var configuracao = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _connectionString,
            ["Jwt:Key"] = JwtDeTeste.Chave,
            ["Jwt:Issuer"] = JwtDeTeste.Issuer,
            ["Jwt:Audience"] = JwtDeTeste.Audience,
            ["Jwt:MinutosDeValidade"] = JwtDeTeste.MinutosDeValidade.ToString(),
            ["LimitesDeTaxa:Global:Limite"] = "1000000",
            ["LimitesDeTaxa:Global:JanelaSegundos"] = "60",
            ["LimitesDeTaxa:Login:Limite"] = "1000000",
            ["LimitesDeTaxa:Login:JanelaSegundos"] = "60",
            ["LimitesDeTaxa:Registro:Limite"] = "1000000",
            ["LimitesDeTaxa:Registro:JanelaSegundos"] = "60"
        };

        if (_configuracaoExtra is not null)
            foreach (var (chave, valor) in _configuracaoExtra)
                configuracao[chave] = valor;

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(configuracao));
        builder.ConfigureServices(servicos => servicos.AddTransient<IStartupFilter, IpDeTesteStartupFilter>());
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();

        // Trava de segurança: nunca rodar migrations no banco real de desenvolvimento
        var nomeDoBanco = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()).Database ?? string.Empty;
        if (!nomeDoBanco.StartsWith(PostgresDeTeste.PrefixoDosBancos, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Os testes não estão usando um banco de teste. Banco em uso: " + nomeDoBanco);

        Migrador.Aplicar(_connectionString);
        return host;
    }

    public void LimparBanco()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();
        db.Database.ExecuteSqlRaw("""TRUNCATE TABLE "Cartoes", "Colunas", "Quadros", "Usuarios" """);
    }

    // Cria um usuário direto no banco (sem passar pelo cadastro, que gasta tempo com o hash da senha)
    // e devolve um cliente que já leva o token dele.
    public SessaoDeTeste CriarSessao()
    {
        using var escopo = Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<KanbanDbContext>();

        var usuario = Semente.NovoUsuario();
        db.Usuarios.Add(usuario);
        db.SaveChanges();

        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", JwtDeTeste.Gerar(usuario.Id, usuario.Email));

        return new SessaoDeTeste(cliente, new UsuarioDeTeste(usuario.Id, usuario.Email));
    }
}

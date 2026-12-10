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

    public KanbanApiFactory(string ambiente = "Development")
    {
        _ambiente = ambiente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_ambiente);

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connectionString,
                ["Jwt:Key"] = JwtDeTeste.Chave,
                ["Jwt:Issuer"] = JwtDeTeste.Issuer,
                ["Jwt:Audience"] = JwtDeTeste.Audience,
                ["Jwt:MinutosDeValidade"] = JwtDeTeste.MinutosDeValidade.ToString()
            }));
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

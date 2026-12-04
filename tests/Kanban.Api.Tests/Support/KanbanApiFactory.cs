using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Kanban.Database;

namespace Kanban.Api.Tests.Support;

public class KanbanApiFactory : WebApplicationFactory<Program>
{
    private readonly string _ambiente;

    private readonly string _connectionString =
        $"Data Source=kanban_test_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _mantemBancoVivo;

    public KanbanApiFactory(string ambiente = "Development")
    {
        _ambiente = ambiente;
        _mantemBancoVivo = new SqliteConnection(_connectionString);
        _mantemBancoVivo.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_ambiente);

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connectionString
            }));
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();

        // Trava de segurança: nunca rodar migrations no banco real de desenvolvimento
        var conexao = db.Database.GetConnectionString() ?? string.Empty;
        if (!conexao.Contains("Mode=Memory", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Os testes não estão usando o banco em memória. Connection string: " + conexao);

        Migrador.Aplicar(_connectionString);
        return host;
    }

    public void LimparBanco()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KanbanDbContext>();
        db.Database.ExecuteSqlRaw("DELETE FROM Cartoes");
        db.Database.ExecuteSqlRaw("DELETE FROM Colunas");
        db.Database.ExecuteSqlRaw("DELETE FROM Quadros");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _mantemBancoVivo.Dispose();
        base.Dispose(disposing);
    }
}
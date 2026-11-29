using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Kanban.Api.Tests.Support;

public class KanbanApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString =
        $"Data Source=kanban_test_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";

    // Um SQLite em memória some quando a última conexão fecha.
    // Esta conexão fica aberta durante o teste para o banco continuar existindo.
    private readonly SqliteConnection _mantemBancoVivo;

    public KanbanApiFactory()
    {
        _mantemBancoVivo = new SqliteConnection(_connectionString);
        _mantemBancoVivo.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Troca a connection string do appsettings.json pela do banco de teste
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

        db.Database.Migrate();
        return host;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _mantemBancoVivo.Dispose();
        base.Dispose(disposing);
    }
}
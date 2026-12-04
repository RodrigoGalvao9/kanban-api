using Kanban.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Kanban.Database;

namespace Kanban.Api.Tests.Support;

public sealed class BancoEmMemoria : IDisposable
{
    private readonly SqliteConnection _conexao;
    private readonly DbContextOptions<KanbanDbContext> _opcoes;

    public BancoEmMemoria()
    {
        var conexao = $"Data Source=teste_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _conexao = new SqliteConnection(conexao);
        _conexao.Open();

        _opcoes = new DbContextOptionsBuilder<KanbanDbContext>()
            .UseSqlite(_conexao)
            .Options;

        Migrador.Aplicar(conexao);
    }

    // Cada chamada devolve um DbContext novo, sobre o mesmo banco.
    public KanbanDbContext CriarContexto() => new(_opcoes);

    public void Dispose() => _conexao.Dispose();
}
using Kanban.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Tests.Support;

public sealed class BancoEmMemoria : IDisposable
{
    private readonly SqliteConnection _conexao;
    private readonly DbContextOptions<KanbanDbContext> _opcoes;

    public BancoEmMemoria()
    {
        _conexao = new SqliteConnection("Data Source=:memory:");
        _conexao.Open();

        _opcoes = new DbContextOptionsBuilder<KanbanDbContext>()
            .UseSqlite(_conexao)
            .Options;

        using var db = CriarContexto();
        db.Database.Migrate();
    }

    // Cada chamada devolve um DbContext novo, sobre o mesmo banco.
    public KanbanDbContext CriarContexto() => new(_opcoes);

    public void Dispose() => _conexao.Dispose();
}
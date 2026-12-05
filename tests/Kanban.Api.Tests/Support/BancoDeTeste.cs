using Kanban.Api.Infrastructure;
using Kanban.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Kanban.Api.Tests.Support;

// Um banco Postgres novo, com as migrations reais aplicadas, só para o teste que o criou.
public sealed class BancoDeTeste : IDisposable
{
    private readonly string _conexao;
    private readonly DbContextOptions<KanbanDbContext> _opcoes;

    public BancoDeTeste()
    {
        _conexao = PostgresDeTeste.CriarBancoNovo();
        Migrador.Aplicar(_conexao);
        _opcoes = CriarOpcoes();
    }

    // Cada chamada devolve um DbContext novo, sobre o mesmo banco.
    public KanbanDbContext CriarContexto() => new(_opcoes);

    // Para testes que precisam de interceptadores (ex.: sincronizar duas gravações simultâneas).
    public DbContextOptions<KanbanDbContext> CriarOpcoes(params IInterceptor[] interceptadores) =>
        new DbContextOptionsBuilder<KanbanDbContext>()
            .UseNpgsql(_conexao)
            .AddInterceptors(interceptadores)
            .Options;

    // O banco some junto com o container (ou fica no servidor externo, que é descartável).
    public void Dispose() { }
}

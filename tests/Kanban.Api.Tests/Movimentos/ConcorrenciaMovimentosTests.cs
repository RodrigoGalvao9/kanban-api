using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Kanban.Api.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Kanban.Database;

namespace Kanban.Api.Tests.Movimentos;

[Trait("Camada", "Service")]
[Trait("Tecnica", "Concorrencia")]
public sealed class ConcorrenciaMovimentosTests
{
    [Fact(DisplayName = "D12: movimentos simultâneos na mesma lacuna não persistem posições duplicadas")]
    public async Task MoverDoisCartoesSimultaneamente_NaoPersistePosicoesDuplicadas()
    {
        var caminhoBanco = Path.Combine(Path.GetTempPath(), $"kanban-concorrencia-{Guid.NewGuid():N}.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = caminhoBanco,
            DefaultTimeout = 10,
            Pooling = false
        }.ToString();

        try
        {
            var opcoes = new DbContextOptionsBuilder<KanbanDbContext>()
                .UseSqlite(connectionString)
                .Options;

            Quadro quadro;
            using (var db = new KanbanDbContext(opcoes))
            {
                Migrador.Aplicar(connectionString);
                quadro = await Semente.QuadroComCartoesAsync(db, [1000, 1002, 2000, 3000]);
            }

            var coluna = quadro.Colunas.Single();
            var cartaoA = coluna.Cartoes.Single(cartao => cartao.Nome == "A").Id;
            var cartaoB = coluna.Cartoes.Single(cartao => cartao.Nome == "B").Id;
            var cartaoC = coluna.Cartoes.Single(cartao => cartao.Nome == "C").Id;
            var cartaoD = coluna.Cartoes.Single(cartao => cartao.Nome == "D").Id;
            var sincronizador = new BarreiraDeSaveChanges(2);
            var opcoesConcorrentes = new DbContextOptionsBuilder<KanbanDbContext>()
                .UseSqlite(connectionString)
                .AddInterceptors(sincronizador)
                .Options;

            var resultados = await Task.WhenAll(
                MoverAsync(opcoesConcorrentes, cartaoC, coluna.Id, cartaoA, cartaoB),
                MoverAsync(opcoesConcorrentes, cartaoD, coluna.Id, cartaoA, cartaoB));

            using var leitura = new KanbanDbContext(opcoes);
            var persistidos = await leitura.Cartoes.AsNoTracking()
                .Where(cartao => cartao.ColunaId == coluna.Id)
                .ToDictionaryAsync(cartao => cartao.Nome, cartao => cartao.Posicao);

            Assert.Single(resultados, resultado => resultado is null);
            Assert.Single(resultados, resultado => resultado is RequisicaoInvalidaException);
            Assert.Equal(4, persistidos.Count);
            Assert.Equal(1000, persistidos["A"]);
            Assert.Equal(1002, persistidos["B"]);
            Assert.Equal(4, persistidos.Values.Distinct().Count());
            Assert.Single(persistidos, cartao => cartao.Value == 1001);
        }
        finally
        {
            foreach (var arquivo in new[] { caminhoBanco, $"{caminhoBanco}-shm", $"{caminhoBanco}-wal" })
            {
                if (File.Exists(arquivo))
                    File.Delete(arquivo);
            }
        }
    }

    private static async Task<Exception?> MoverAsync(
        DbContextOptions<KanbanDbContext> opcoes,
        int cartaoId,
        int colunaId,
        int anteriorId,
        int posteriorId)
    {
        using var db = new KanbanDbContext(opcoes);
        var service = new CartaoService(db);
        try
        {
            await service.MoverAsync(cartaoId, new MoverCartaoDto
            {
                ColunaDestinoId = colunaId,
                CartaoAnteriorId = anteriorId,
                CartaoPosteriorId = posteriorId
            });
            return null;
        }
        catch (RequisicaoInvalidaException ex)
        {
            return ex;
        }
    }

    private sealed class BarreiraDeSaveChanges(int quantidade)
        : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource<bool> _todosAguardando = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private int _aguardando;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _aguardando) == quantidade)
                _todosAguardando.TrySetResult(true);

            try
            {
                await _todosAguardando.Task.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken);
            }
            catch (TimeoutException)
            {
            }

            return result;
        }
    }
}

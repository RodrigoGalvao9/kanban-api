using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Kanban.Api.Tests.Movimentos;

[Trait("Camada", "Service")]
[Trait("Tecnica", "Concorrencia")]
public sealed class ConcorrenciaMovimentosTests
{
    [Fact(DisplayName = "D12: movimentos simultâneos na mesma lacuna não persistem posições duplicadas")]
    public async Task MoverDoisCartoesSimultaneamente_NaoPersistePosicoesDuplicadas()
    {
        using var banco = new BancoDeTeste();

        Quadro quadro;
        using (var db = banco.CriarContexto())
            quadro = await Semente.QuadroComCartoesAsync(db, [1000, 1002, 2000, 3000]);

        var coluna = quadro.Colunas.Single();
        var cartaoA = coluna.Cartoes.Single(cartao => cartao.Nome == "A").Id;
        var cartaoB = coluna.Cartoes.Single(cartao => cartao.Nome == "B").Id;
        var cartaoC = coluna.Cartoes.Single(cartao => cartao.Nome == "C").Id;
        var cartaoD = coluna.Cartoes.Single(cartao => cartao.Nome == "D").Id;

        // Faz as duas transações chegarem juntas ao SaveChanges, para provocar a corrida.
        // Com o bloqueio do quadro, a segunda fica esperando a primeira e a barreira
        // vence por tempo (1 s); sem o bloqueio, as duas gravariam a mesma posição.
        var sincronizador = new BarreiraDeSaveChanges(2);
        var opcoesConcorrentes = banco.CriarOpcoes(sincronizador);

        var resultados = await Task.WhenAll(
            MoverAsync(opcoesConcorrentes, cartaoC, coluna.Id, cartaoA, cartaoB),
            MoverAsync(opcoesConcorrentes, cartaoD, coluna.Id, cartaoA, cartaoB));

        using var leitura = banco.CriarContexto();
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

    [Fact(DisplayName = "Criações simultâneas de colunas no mesmo quadro não persistem posições duplicadas")]
    public async Task CriarColunasSimultaneamente_NaoPersistePosicoesDuplicadas()
    {
        using var banco = new BancoDeTeste();

        Quadro quadro;
        using (var db = banco.CriarContexto())
            quadro = await Semente.QuadroComColunasAsync(db);

        var criacoes = Enumerable.Range(1, 8).Select(async numero =>
        {
            using var db = banco.CriarContexto();
            return await new ColunaService(db, new UsuarioAtualFixo(quadro.UsuarioId)).CriarAsync(
                quadro.Id, new CriarColunaDto { Nome = $"Coluna {numero}", Cor = Cor.Cor1 });
        });

        var criadas = await Task.WhenAll(criacoes);

        Assert.Equal(8, criadas.Select(coluna => coluna.Posicao).Distinct().Count());
    }

    [Fact(DisplayName = "Criações simultâneas de cartões na mesma coluna não persistem posições duplicadas")]
    public async Task CriarCartoesSimultaneamente_NaoPersistePosicoesDuplicadas()
    {
        using var banco = new BancoDeTeste();

        Quadro quadro;
        using (var db = banco.CriarContexto())
            quadro = await Semente.QuadroComCartoesAsync(db, Array.Empty<long>());

        var colunaId = quadro.Colunas.Single().Id;

        var criacoes = Enumerable.Range(1, 8).Select(async numero =>
        {
            using var db = banco.CriarContexto();
            return await new CartaoService(db, new UsuarioAtualFixo(quadro.UsuarioId)).CriarAsync(
                colunaId, new CriarCartaoDto { Nome = $"Cartão {numero}", Cor = Cor.Cor1 });
        });

        var criados = await Task.WhenAll(criacoes);

        Assert.Equal(8, criados.Select(cartao => cartao.Posicao).Distinct().Count());
    }

    private static async Task<Exception?> MoverAsync(
        DbContextOptions<KanbanDbContext> opcoes,
        int cartaoId,
        int colunaId,
        int anteriorId,
        int posteriorId)
    {
        using var db = new KanbanDbContext(opcoes);
        var service = await ServicosDeTeste.CartaoServiceComoDonoDoCartaoAsync(db, cartaoId);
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

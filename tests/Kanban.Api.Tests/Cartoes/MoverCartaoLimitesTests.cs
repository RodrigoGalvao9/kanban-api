using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Cartoes;

[Trait("Camada", "Service")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Desenho", "ValorLimite")]
public class MoverCartaoLimitesTests : IDisposable
{
    private readonly BancoDeTeste _banco = new();

    public void Dispose() => _banco.Dispose();

    private async Task<Quadro> SemearAsync(params long[] posicoesDosCartoes)
    {
        using var db = _banco.CriarContexto();
        return await Semente.QuadroComCartoesAsync(db, posicoesDosCartoes);
    }

    private async Task<CartaoCompletoDto> MoverAsync(
        int cartaoId, int colunaDestinoId, int? anteriorId, int? posteriorId)
    {
        using var db = _banco.CriarContexto();
        var service = await ServicosDeTeste.CartaoServiceComoDonoDoCartaoAsync(db, cartaoId);
        return await service.MoverAsync(cartaoId, new MoverCartaoDto
        {
            ColunaDestinoId = colunaDestinoId,
            CartaoAnteriorId = anteriorId,
            CartaoPosteriorId = posteriorId
        });
    }

    private async Task<Dictionary<string, long>> LerPosicoesAsync(int quadroId)
    {
        using var db = _banco.CriarContexto();
        return await db.Cartoes.AsNoTracking()
            .Where(c => c.Coluna.QuadroId == quadroId)
            .ToDictionaryAsync(c => c.Nome, c => c.Posicao);
    }

    private static string[] Ordem(Dictionary<string, long> posicoes) =>
        posicoes.OrderBy(p => p.Value).Select(p => p.Key).ToArray();

    // Cartões: A (anterior) em 1000, B (posterior) na posição do teste, C (movido) em 9000
    [Theory(DisplayName = "Meio: só reindexa quando a diferença entre os vizinhos é menor que 2")]
    [InlineData(1001, true, 0)]
    [InlineData(1002, false, 1001)]
    [InlineData(1003, false, 1001)]
    [InlineData(1004, false, 1002)]
    public async Task Meio_LimiarDeReindexacao(long posicaoDoPosterior, bool reindexa, long posicaoEsperada)
    {
        var q = await SemearAsync(1000, posicaoDoPosterior, 9000);
        var coluna = q.Colunas[0];
        var (a, b, c) = (coluna.Cartoes[0].Id, coluna.Cartoes[1].Id, coluna.Cartoes[2].Id);

        var resultado = await MoverAsync(c, coluna.Id, anteriorId: a, posteriorId: b);

        var posicoes = await LerPosicoesAsync(q.Id);
        if (reindexa)
        {
            Assert.Equal(new[] { "A", "C", "B" }, Ordem(posicoes));
            Assert.Equal(1 * Posicoes.Passo, posicoes["A"]);
            Assert.Equal(2 * Posicoes.Passo, posicoes["C"]);
            Assert.Equal(3 * Posicoes.Passo, posicoes["B"]);
        }
        else
        {
            Assert.Equal(posicaoEsperada, resultado.Posicao);
            Assert.Equal(1000, posicoes["A"]);
            Assert.Equal(posicaoDoPosterior, posicoes["B"]);
        }
    }

    // Cartões: A (o primeiro) na posição do teste, B (movido para o início) em 9000
    [Theory(DisplayName = "Início: só reindexa quando o primeiro cartão está a menos de 2 do zero")]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 1)]
    [InlineData(3, false, 1)]
    [InlineData(4, false, 2)]
    public async Task Inicio_LimiarDeReindexacao(long posicaoDoPrimeiro, bool reindexa, long posicaoEsperada)
    {
        var q = await SemearAsync(posicaoDoPrimeiro, 9000);
        var coluna = q.Colunas[0];
        var (a, b) = (coluna.Cartoes[0].Id, coluna.Cartoes[1].Id);

        var resultado = await MoverAsync(b, coluna.Id, anteriorId: null, posteriorId: a);

        var posicoes = await LerPosicoesAsync(q.Id);
        if (reindexa)
        {
            Assert.Equal(new[] { "B", "A" }, Ordem(posicoes));
            Assert.Equal(1 * Posicoes.Passo, posicoes["B"]);
            Assert.Equal(2 * Posicoes.Passo, posicoes["A"]);
        }
        else
        {
            Assert.Equal(posicaoEsperada, resultado.Posicao);
            Assert.Equal(posicaoDoPrimeiro, posicoes["A"]);
        }
    }
}
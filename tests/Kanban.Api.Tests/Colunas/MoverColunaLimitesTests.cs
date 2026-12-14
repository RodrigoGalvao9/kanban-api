using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Colunas;

[Trait("Camada", "Service")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Desenho", "ValorLimite")]
public class MoverColunaLimitesTests : IDisposable
{
    private readonly BancoDeTeste _banco = new();
    private int _usuarioId;

    public void Dispose() => _banco.Dispose();

    private async Task<Quadro> SemearAsync(params long[] posicoes)
    {
        using var db = _banco.CriarContexto();
        var quadro = await Semente.QuadroComColunasAsync(db, posicoes);
        _usuarioId = quadro.UsuarioId;
        return quadro;
    }

    private async Task<ColunaDto> MoverAsync(int colunaId, int? anteriorId, int? posteriorId)
    {
        using var db = _banco.CriarContexto();
        var service = new ColunaService(db, new UsuarioAtualFixo(_usuarioId));
        return await service.MoverAsync(colunaId, new MoverColunaDto
        {
            ColunaAnteriorId = anteriorId,
            ColunaPosteriorId = posteriorId
        });
    }

    private async Task<Dictionary<string, long>> LerPosicoesAsync(int quadroId)
    {
        using var db = _banco.CriarContexto();
        return await db.Colunas.AsNoTracking()
            .Where(c => c.QuadroId == quadroId)
            .ToDictionaryAsync(c => c.Nome, c => c.Posicao);
    }

    private static string[] Ordem(Dictionary<string, long> posicoes) =>
        posicoes.OrderBy(p => p.Value).Select(p => p.Key).ToArray();

    // Colunas: C1 (anterior) em 1000, C2 (posterior) na posição do teste, C3 (movida) em 9000
    [Theory(DisplayName = "Meio: só reindexa quando a diferença entre as vizinhas é menor que 2")]
    [InlineData(1001, true, 0)]     // diferença 1: não cabe
    [InlineData(1002, false, 1001)] // diferença 2: cabe (1000 + 2/2)
    [InlineData(1003, false, 1001)] // diferença 3: 1000 + 3/2 = 1001
    [InlineData(1004, false, 1002)] // diferença 4: 1000 + 4/2 = 1002
    public async Task Meio_LimiarDeReindexacao(long posicaoDaPosterior, bool reindexa, long posicaoEsperada)
    {
        var q = await SemearAsync(1000, posicaoDaPosterior, 9000);
        var c = q.Colunas;

        var resultado = await MoverAsync(c[2].Id, anteriorId: c[0].Id, posteriorId: c[1].Id);

        var posicoes = await LerPosicoesAsync(q.Id);
        if (reindexa)
        {
            Assert.Equal(new[] { "C1", "C3", "C2" }, Ordem(posicoes));
            Assert.Equal(1 * Posicoes.Passo, posicoes["C1"]);
            Assert.Equal(2 * Posicoes.Passo, posicoes["C3"]);
            Assert.Equal(3 * Posicoes.Passo, posicoes["C2"]);
        }
        else
        {
            Assert.Equal(posicaoEsperada, resultado.Posicao);
            Assert.Equal(1000, posicoes["C1"]);
            Assert.Equal(posicaoDaPosterior, posicoes["C2"]);
        }
    }

    // Colunas: C1 (a primeira) na posição do teste, C2 (movida para o início) em 9000
    [Theory(DisplayName = "Início: só reindexa quando a primeira coluna está a menos de 2 do zero")]
    [InlineData(1, true, 0)]    // 0 e 1: não cabe
    [InlineData(2, false, 1)]   // 0 + 2/2
    [InlineData(3, false, 1)]   // 0 + 3/2 = 1
    [InlineData(4, false, 2)]   // 0 + 4/2 = 2
    public async Task Inicio_LimiarDeReindexacao(long posicaoDaPrimeira, bool reindexa, long posicaoEsperada)
    {
        var q = await SemearAsync(posicaoDaPrimeira, 9000);
        var c = q.Colunas;

        var resultado = await MoverAsync(c[1].Id, anteriorId: null, posteriorId: c[0].Id);

        var posicoes = await LerPosicoesAsync(q.Id);
        if (reindexa)
        {
            Assert.Equal(new[] { "C2", "C1" }, Ordem(posicoes));
            Assert.Equal(1 * Posicoes.Passo, posicoes["C2"]);
            Assert.Equal(2 * Posicoes.Passo, posicoes["C1"]);
        }
        else
        {
            Assert.Equal(posicaoEsperada, resultado.Posicao);
            Assert.Equal(posicaoDaPrimeira, posicoes["C1"]);
        }
    }
}
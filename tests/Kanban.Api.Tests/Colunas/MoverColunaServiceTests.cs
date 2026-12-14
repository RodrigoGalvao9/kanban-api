using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Colunas;

[Trait("Camada", "Service")]
[Trait("Tecnica", "CaixaBranca")]
public class MoverColunaServiceTests : IDisposable
{
    private readonly BancoDeTeste _banco = new();
    private int _usuarioId;

    public void Dispose() => _banco.Dispose();

    // ---------- Ajudantes ----------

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

    // ---------- Ramo: vai para o fim (sem posterior) ----------

    [Fact(DisplayName = "Fim: com anterior e sem posterior, a posição é a da última + passo")]
    public async Task Mover_ParaOFim_UsaUltimaPosicaoMaisPasso()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[0].Id, anteriorId: c[2].Id, posteriorId: null);

        Assert.Equal(4000, resultado.Posicao);
        Assert.Equal(new[] { "C2", "C3", "C1" }, Ordem(await LerPosicoesAsync(quadro.Id)));
    }

    [Fact(DisplayName = "Fim: coluna única, sem referências, fica na primeira posição (1 passo)")]
    public async Task Mover_ColunaUnica_FicaNoPrimeiroPasso()
    {
        var quadro = await SemearAsync(1000);

        var resultado = await MoverAsync(quadro.Colunas[0].Id, null, null);

        Assert.Equal(1000, resultado.Posicao);
    }

    // ---------- Ramo: início e meio com espaço (média) ----------

    [Fact(DisplayName = "Início: sem anterior, a posição é metade da posição da primeira")]
    public async Task Mover_ParaOInicio_UsaMetadeDaPrimeira()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[2].Id, anteriorId: null, posteriorId: c[0].Id);

        Assert.Equal(500, resultado.Posicao);
        Assert.Equal(new[] { "C3", "C1", "C2" }, Ordem(await LerPosicoesAsync(quadro.Id)));
    }

    [Fact(DisplayName = "Meio: entre duas colunas, a posição é a média e as outras não mudam")]
    public async Task Mover_ParaOMeio_UsaAMediaEMantemAsOutras()
    {
        var quadro = await SemearAsync(1000, 2000, 3000, 4000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[3].Id, anteriorId: c[0].Id, posteriorId: c[1].Id);

        Assert.Equal(1500, resultado.Posicao);
        var posicoes = await LerPosicoesAsync(quadro.Id);
        Assert.Equal(1000, posicoes["C1"]);
        Assert.Equal(2000, posicoes["C2"]);
        Assert.Equal(3000, posicoes["C3"]);
        Assert.Equal(1500, posicoes["C4"]);
    }

    [Fact(DisplayName = "Meio: mover para frente na própria lista ignora a posição antiga da coluna")]
    public async Task Mover_ParaFrenteNaMesmaLista_IgnoraAPosicaoAntiga()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[0].Id, anteriorId: c[1].Id, posteriorId: c[2].Id);

        Assert.Equal(2500, resultado.Posicao);
        Assert.Equal(new[] { "C2", "C1", "C3" }, Ordem(await LerPosicoesAsync(quadro.Id)));
    }

    [Fact(DisplayName = "Mover para onde já está não muda a ordem")]
    public async Task Mover_ParaOndeJaEsta_NaoMudaAOrdem()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[0].Id, anteriorId: null, posteriorId: c[1].Id);

        Assert.Equal(1000, resultado.Posicao);
        Assert.Equal(new[] { "C1", "C2", "C3" }, Ordem(await LerPosicoesAsync(quadro.Id)));
    }

    // ---------- Ramo: a condição "tem espaço?" (diferença >= 2) ----------

    [Fact(DisplayName = "Diferença exata de 2 entre vizinhas ainda cabe: usa a posição do meio, sem reindexar")]
    public async Task Mover_VizinhasComDiferencaDe2_NaoReindexa()
    {
        var quadro = await SemearAsync(1000, 1002, 3000);
        var c = quadro.Colunas;

        var resultado = await MoverAsync(c[2].Id, anteriorId: c[0].Id, posteriorId: c[1].Id);

        Assert.Equal(1001, resultado.Posicao);
        var posicoes = await LerPosicoesAsync(quadro.Id);
        Assert.Equal(1000, posicoes["C1"]);
        Assert.Equal(1002, posicoes["C2"]);
    }

    [Fact(DisplayName = "Diferença de 1 entre vizinhas não cabe: reindexa tudo em 1000, 2000, 3000")]
    public async Task Mover_VizinhasSemEspaco_ReindexaTudo()
    {
        var quadro = await SemearAsync(1000, 1001, 3000);
        var c = quadro.Colunas;

        await MoverAsync(c[2].Id, anteriorId: c[0].Id, posteriorId: c[1].Id);

        var posicoes = await LerPosicoesAsync(quadro.Id);
        Assert.Equal(new[] { "C1", "C3", "C2" }, Ordem(posicoes));
        Assert.Equal(1 * Posicoes.Passo, posicoes["C1"]);
        Assert.Equal(2 * Posicoes.Passo, posicoes["C3"]);
        Assert.Equal(3 * Posicoes.Passo, posicoes["C2"]);
    }

    [Fact(DisplayName = "Reindexa também quando a primeira coluna está na posição 1 e a movida vai para o início")]
    public async Task Mover_ParaOInicioSemEspaco_ReindexaTudo()
    {
        var quadro = await SemearAsync(1, 5000, 6000);
        var c = quadro.Colunas;

        await MoverAsync(c[2].Id, anteriorId: null, posteriorId: c[0].Id);

        var posicoes = await LerPosicoesAsync(quadro.Id);
        Assert.Equal(new[] { "C3", "C1", "C2" }, Ordem(posicoes));
        Assert.Equal(1 * Posicoes.Passo, posicoes["C3"]);
        Assert.Equal(2 * Posicoes.Passo, posicoes["C1"]);
        Assert.Equal(3 * Posicoes.Passo, posicoes["C2"]);
    }

    [Fact(DisplayName = "A reindexação de um quadro não mexe nas colunas de outro quadro")]
    public async Task Mover_Reindexacao_NaoAfetaOutroQuadro()
    {
        var a = await SemearAsync(1000, 1001, 3000);
        var b = await SemearAsync(10, 11, 12);

        await MoverAsync(a.Colunas[2].Id, anteriorId: a.Colunas[0].Id, posteriorId: a.Colunas[1].Id);

        var posicoesB = await LerPosicoesAsync(b.Id);
        Assert.Equal(10, posicoesB["C1"]);
        Assert.Equal(11, posicoesB["C2"]);
        Assert.Equal(12, posicoesB["C3"]);
    }

    // ---------- Ramos de erro ----------

    [Fact(DisplayName = "Erro: coluna inexistente lança NaoEncontrado")]
    public async Task Mover_ColunaInexistente_LancaNaoEncontrado()
    {
        await Assert.ThrowsAsync<NaoEncontradoException>(() => MoverAsync(999_999, null, null));
    }

    [Fact(DisplayName = "Erro: anterior inexistente lança RequisicaoInvalida")]
    public async Task Mover_AnteriorInexistente_LancaRequisicaoInvalida()
    {
        var quadro = await SemearAsync(1000, 2000);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(quadro.Colunas[0].Id, anteriorId: 999_999, posteriorId: null));
    }

    [Fact(DisplayName = "Erro: anterior igual à própria coluna lança RequisicaoInvalida")]
    public async Task Mover_AnteriorEhAPropriaColuna_LancaRequisicaoInvalida()
    {
        var quadro = await SemearAsync(1000, 2000);
        var c = quadro.Colunas;

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(c[0].Id, anteriorId: c[0].Id, posteriorId: null));
    }

    [Fact(DisplayName = "Erro: anterior de outro quadro lança RequisicaoInvalida")]
    public async Task Mover_AnteriorDeOutroQuadro_LancaRequisicaoInvalida()
    {
        var a = await SemearAsync(1000, 2000);
        var b = await SemearAsync(1000);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(a.Colunas[0].Id, anteriorId: b.Colunas[0].Id, posteriorId: null));
    }

    [Fact(DisplayName = "Erro: sem posterior, mas existe coluna depois do anterior; lança e não altera nada")]
    public async Task Mover_PosteriorAusenteMasExisteColunaDepois_LancaENaoAltera()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(c[2].Id, anteriorId: c[0].Id, posteriorId: null));

        var posicoes = await LerPosicoesAsync(quadro.Id);
        Assert.Equal(1000, posicoes["C1"]);
        Assert.Equal(2000, posicoes["C2"]);
        Assert.Equal(3000, posicoes["C3"]);
    }

    [Fact(DisplayName = "Erro: posterior informado, mas o anterior é a última coluna, lança RequisicaoInvalida")]
    public async Task Mover_PosteriorInformadoMasDeveriaSerOFim_LancaRequisicaoInvalida()
    {
        var quadro = await SemearAsync(1000, 2000, 3000);
        var c = quadro.Colunas;

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(c[0].Id, anteriorId: c[2].Id, posteriorId: c[1].Id));
    }

    [Fact(DisplayName = "Erro: sem nenhuma referência, mas existem outras colunas, lança RequisicaoInvalida")]
    public async Task Mover_SemReferenciasComOutrasColunas_LancaRequisicaoInvalida()
    {
        var quadro = await SemearAsync(1000, 2000);

        await Assert.ThrowsAsync<RequisicaoInvalidaException>(
            () => MoverAsync(quadro.Colunas[0].Id, null, null));
    }
}
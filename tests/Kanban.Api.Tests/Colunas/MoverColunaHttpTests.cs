using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Colunas;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class MoverColunaHttpTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    private Task<HttpResponseMessage> MoverAsync(int colunaId, int? anteriorId, int? posteriorId) =>
        Client.PatchJsonAsync(
            $"/api/v1/colunas/{colunaId}/posicao",
            new { colunaAnteriorId = anteriorId, colunaPosteriorId = posteriorId });

    private async Task<string[]> NomesNaOrdemAsync(int quadroId) =>
        (await Client.AbrirQuadroAsync(quadroId)).Colunas.Select(c => c.Nome).ToArray();

    private async Task<(int QuadroId, List<ColunaDetalheResposta> Colunas)> NovoQuadroAsync(params string[] nomes)
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var colunas = new List<ColunaDetalheResposta>();
        foreach (var nome in nomes)
            colunas.Add(await Client.CriarColunaAsync(quadro.Id, nome));
        return (quadro.Id, colunas);
    }

    // Estes testes são os que exigem o OrderBy no "Abrir quadro": depois de mover,
    // a ordem de criação deixa de coincidir com a ordem de posição.

    [Fact(DisplayName = "Mover para o início: a coluna passa a ser a primeira")]
    public async Task Mover_ParaOInicio_AColunaFicaPrimeira()
    {
        var (quadroId, c) = await NovoQuadroAsync("A", "B", "C");

        var resposta = await MoverAsync(c[2].Id, anteriorId: null, posteriorId: c[0].Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "C", "A", "B" }, await NomesNaOrdemAsync(quadroId));
    }

    [Fact(DisplayName = "Mover para o meio: a coluna fica entre as duas referências")]
    public async Task Mover_ParaOMeio_AColunaFicaEntreAsReferencias()
    {
        var (quadroId, c) = await NovoQuadroAsync("A", "B", "C", "D");

        var resposta = await MoverAsync(c[3].Id, anteriorId: c[0].Id, posteriorId: c[1].Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "A", "D", "B", "C" }, await NomesNaOrdemAsync(quadroId));
    }

    [Fact(DisplayName = "Mover para o fim: a coluna passa a ser a última")]
    public async Task Mover_ParaOFim_AColunaFicaUltima()
    {
        var (quadroId, c) = await NovoQuadroAsync("A", "B", "C");

        var resposta = await MoverAsync(c[0].Id, anteriorId: c[2].Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "B", "C", "A" }, await NomesNaOrdemAsync(quadroId));
    }

    [Fact(DisplayName = "Mover preserva id, quadro, nome e cor da coluna")]
    public async Task Mover_PreservaOsDemaisDados()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var a = await Client.CriarColunaAsync(quadro.Id, "A", cor: 2);
        var b = await Client.CriarColunaAsync(quadro.Id, "B", cor: 3);

        var resposta = await MoverAsync(b.Id, anteriorId: null, posteriorId: a.Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movida = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(movida);
        Assert.Equal(b.Id, movida.Id);
        Assert.Equal(quadro.Id, movida.QuadroId);
        Assert.Equal("B", movida.Nome);
        Assert.Equal(3, movida.Cor);
    }

    [Fact(DisplayName = "Mover: coluna inexistente devolve 404")]
    public async Task Mover_ColunaInexistente_Retorna404()
    {
        var resposta = await MoverAsync(IdInexistente, null, null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: referências que não são vizinhas devolvem 400 com mensagem")]
    public async Task Mover_ReferenciasQueNaoSaoVizinhas_Retorna400()
    {
        var (quadroId, c) = await NovoQuadroAsync("A", "B", "C", "D");

        var resposta = await MoverAsync(c[3].Id, anteriorId: c[0].Id, posteriorId: c[2].Id);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.False(string.IsNullOrWhiteSpace(erro.Detail));
        // e a ordem não mudou
        Assert.Equal(new[] { "A", "B", "C", "D" }, await NomesNaOrdemAsync(quadroId));
    }

    [Fact(DisplayName = "Mover: anterior igual à própria coluna devolve 400")]
    public async Task Mover_AnteriorEhAPropriaColuna_Retorna400()
    {
        var (_, c) = await NovoQuadroAsync("A", "B");

        var resposta = await MoverAsync(c[0].Id, anteriorId: c[0].Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: referência de outro quadro devolve 400")]
    public async Task Mover_ReferenciaDeOutroQuadro_Retorna400()
    {
        var (_, c) = await NovoQuadroAsync("A", "B");
        var estudos = await Client.CriarQuadroAsync("Estudos");
        var colunaDeFora = await Client.CriarColunaAsync(estudos.Id, "X");

        var resposta = await MoverAsync(c[0].Id, anteriorId: colunaDeFora.Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
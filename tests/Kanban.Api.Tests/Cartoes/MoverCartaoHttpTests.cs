using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Cartoes;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class MoverCartaoHttpTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // ---------- Ajudantes ----------

    private Task<HttpResponseMessage> MoverAsync(
        int cartaoId, int colunaDestinoId, int? anteriorId, int? posteriorId) =>
        Client.PatchJsonAsync(
            $"/api/v1/cartoes/{cartaoId}/posicao",
            new { colunaDestinoId, cartaoAnteriorId = anteriorId, cartaoPosteriorId = posteriorId });

    private async Task<(QuadroResposta Quadro, ColunaDetalheResposta Todo, ColunaDetalheResposta Doing)>
        NovoQuadroAsync()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        return (quadro, todo, doing);
    }

    private async Task<Dictionary<string, CartaoDetalheResposta>> CriarCartoesAsync(
        int colunaId, params string[] nomes)
    {
        var criados = new Dictionary<string, CartaoDetalheResposta>();
        foreach (var nome in nomes)
            criados[nome] = await Client.CriarCartaoAsync(colunaId, nome);
        return criados;
    }

    private async Task<(string[] Todo, string[] Doing)> OrdemAsync(int quadroId)
    {
        var aberto = await Client.AbrirQuadroAsync(quadroId);
        string[] Nomes(string coluna) =>
            aberto.Colunas.Single(c => c.Nome == coluna).Cartoes.Select(x => x.Nome).ToArray();
        return (Nomes("Todo"), Nomes("Doing"));
    }

    // ---------- Dentro da mesma coluna ----------

    [Fact(DisplayName = "Mesma coluna, início: o cartão passa a ser o primeiro")]
    public async Task Mover_ParaOInicio_OCartaoFicaPrimeiro()
    {
        var (quadro, todo, _) = await NovoQuadroAsync();
        var c = await CriarCartoesAsync(todo.Id, "A", "B", "C");

        var resposta = await MoverAsync(c["C"].Id, todo.Id, anteriorId: null, posteriorId: c["A"].Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "C", "A", "B" }, (await OrdemAsync(quadro.Id)).Todo);
    }

    [Fact(DisplayName = "Mesma coluna, meio: o cartão fica entre as duas referências")]
    public async Task Mover_ParaOMeio_OCartaoFicaEntreAsReferencias()
    {
        var (quadro, todo, _) = await NovoQuadroAsync();
        var c = await CriarCartoesAsync(todo.Id, "A", "B", "C");

        var resposta = await MoverAsync(c["C"].Id, todo.Id, anteriorId: c["A"].Id, posteriorId: c["B"].Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "A", "C", "B" }, (await OrdemAsync(quadro.Id)).Todo);
    }

    [Fact(DisplayName = "Mesma coluna, fim: o cartão passa a ser o último")]
    public async Task Mover_ParaOFim_OCartaoFicaUltimo()
    {
        var (quadro, todo, _) = await NovoQuadroAsync();
        var c = await CriarCartoesAsync(todo.Id, "A", "B", "C");

        var resposta = await MoverAsync(c["A"].Id, todo.Id, anteriorId: c["C"].Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new[] { "B", "C", "A" }, (await OrdemAsync(quadro.Id)).Todo);
    }

    // ---------- Para outra coluna ----------

    [Fact(DisplayName = "Outra coluna, fim: o cartão sai da coluna antiga e entra no fim da nova")]
    public async Task Mover_ParaOFimDeOutraColuna()
    {
        var (quadro, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A", "B", "C");
        var x = await CriarCartoesAsync(doing.Id, "X", "Y");

        var resposta = await MoverAsync(a["A"].Id, doing.Id, anteriorId: x["Y"].Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var ordem = await OrdemAsync(quadro.Id);
        Assert.Equal(new[] { "B", "C" }, ordem.Todo);
        Assert.Equal(new[] { "X", "Y", "A" }, ordem.Doing);
    }

    [Fact(DisplayName = "Outra coluna, meio: o cartão entra entre as duas referências do destino")]
    public async Task Mover_ParaOMeioDeOutraColuna()
    {
        var (quadro, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A", "B", "C");
        var x = await CriarCartoesAsync(doing.Id, "X", "Y");

        var resposta = await MoverAsync(a["B"].Id, doing.Id, anteriorId: x["X"].Id, posteriorId: x["Y"].Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movido = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(movido);
        Assert.Equal(doing.Id, movido.ColunaId);

        var ordem = await OrdemAsync(quadro.Id);
        Assert.Equal(new[] { "A", "C" }, ordem.Todo);
        Assert.Equal(new[] { "X", "B", "Y" }, ordem.Doing);
    }

    [Fact(DisplayName = "Coluna de destino vazia: o cartão vai para ela sem referências")]
    public async Task Mover_ParaColunaVazia()
    {
        var (quadro, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A", "B", "C");

        var resposta = await MoverAsync(a["A"].Id, doing.Id, anteriorId: null, posteriorId: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var ordem = await OrdemAsync(quadro.Id);
        Assert.Equal(new[] { "B", "C" }, ordem.Todo);
        Assert.Equal(new[] { "A" }, ordem.Doing);
    }

    [Fact(DisplayName = "Mover preserva id, nome, cor e descrição do cartão")]
    public async Task Mover_PreservaOsDemaisDados()
    {
        var (_, todo, doing) = await NovoQuadroAsync();
        var cartao = await Client.CriarCartaoAsync(todo.Id, "Estudar", cor: 3, descricao: "Capítulo 3");

        var resposta = await MoverAsync(cartao.Id, doing.Id, anteriorId: null, posteriorId: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var movido = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(movido);
        Assert.Equal(cartao.Id, movido.Id);
        Assert.Equal(doing.Id, movido.ColunaId);
        Assert.Equal("Estudar", movido.Nome);
        Assert.Equal(3, movido.Cor);
        Assert.Equal("Capítulo 3", movido.Descricao);
    }

    // ---------- Erros ----------

    [Fact(DisplayName = "Mover: cartão inexistente devolve 404")]
    public async Task Mover_CartaoInexistente_Retorna404()
    {
        var (_, todo, _) = await NovoQuadroAsync();

        var resposta = await MoverAsync(IdInexistente, todo.Id, null, null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: coluna de destino inexistente devolve 404")]
    public async Task Mover_DestinoInexistente_Retorna404()
    {
        var (_, todo, _) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A");

        var resposta = await MoverAsync(a["A"].Id, IdInexistente, null, null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: referências que não são vizinhas devolvem 400 e a ordem não muda")]
    public async Task Mover_ReferenciasQueNaoSaoVizinhas_Retorna400()
    {
        var (quadro, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A", "B", "C");
        var x = await CriarCartoesAsync(doing.Id, "X", "Y", "Z");

        var resposta = await MoverAsync(a["A"].Id, doing.Id, anteriorId: x["X"].Id, posteriorId: x["Z"].Id);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.False(string.IsNullOrWhiteSpace(erro.Detail));

        var ordem = await OrdemAsync(quadro.Id);
        Assert.Equal(new[] { "A", "B", "C" }, ordem.Todo);
        Assert.Equal(new[] { "X", "Y", "Z" }, ordem.Doing);
    }

    [Fact(DisplayName = "Mover: anterior de outra coluna (não a de destino) devolve 400")]
    public async Task Mover_AnteriorDeOutraColuna_Retorna400()
    {
        var (_, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A", "B");
        var x = await CriarCartoesAsync(doing.Id, "X");

        var resposta = await MoverAsync(a["A"].Id, todo.Id, anteriorId: x["X"].Id, posteriorId: null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: coluna de destino de outro quadro devolve 400")]
    public async Task Mover_DestinoDeOutroQuadro_Retorna400()
    {
        var (_, todo, _) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A");
        var estudos = await Client.CriarQuadroAsync("Estudos");
        var colunaDeFora = await Client.CriarColunaAsync(estudos.Id, "Todo");

        var resposta = await MoverAsync(a["A"].Id, colunaDeFora.Id, null, null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: corpo sem coluna de destino devolve 400")]
    public async Task Mover_SemColunaDestino_Retorna400()
    {
        var (_, todo, _) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A");

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/cartoes/{a["A"].Id}/posicao",
            new { cartaoAnteriorId = (int?)null });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Mover: nome já existente na coluna de destino devolve 409 e nada muda")]
    public async Task Mover_NomeDuplicadoNoDestino_Retorna409()
    {
        var (quadro, todo, doing) = await NovoQuadroAsync();
        var a = await CriarCartoesAsync(todo.Id, "A");
        await CriarCartoesAsync(doing.Id, "A"); // outro "A" na coluna de destino

        var resposta = await MoverAsync(a["A"].Id, doing.Id, null, null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var ordem = await OrdemAsync(quadro.Id);
        Assert.Equal(new[] { "A" }, ordem.Todo);
        Assert.Equal(new[] { "A" }, ordem.Doing);
    }
}
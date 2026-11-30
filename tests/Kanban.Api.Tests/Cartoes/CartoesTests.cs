using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Cartoes;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class CartoesTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // Quadro "Trabalho" com uma coluna, para os testes que só precisam de um lugar onde criar cartões
    private async Task<ColunaDetalheResposta> NovaColunaAsync(string nomeColuna = "A fazer")
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        return await Client.CriarColunaAsync(quadro.Id, nomeColuna);
    }

    // ---------- Criar ----------

    [Fact(DisplayName = "Criar: só com nome e cor devolve 201 e a descrição vem nula")]
    public async Task Criar_SemDescricao_Retorna201ComDescricaoNula()
    {
        var coluna = await NovaColunaAsync();

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes", new { nome = "Estudar", cor = 2 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(criado);
        Assert.True(criado.Id > 0);
        Assert.Equal(coluna.Id, criado.ColunaId);
        Assert.Equal("Estudar", criado.Nome);
        Assert.Equal(2, criado.Cor);
        Assert.Null(criado.Descricao);
    }

    [Fact(DisplayName = "Criar: com descrição devolve 201 e a descrição informada")]
    public async Task Criar_ComDescricao_Retorna201ComDescricao()
    {
        var coluna = await NovaColunaAsync();

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes",
            new { nome = "Estudar", cor = 1, descricao = "Capítulo 3" });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(criado);
        Assert.Equal("Capítulo 3", criado.Descricao);
    }

    [Fact(DisplayName = "Criar: descrição só com espaços é gravada como nula")]
    public async Task Criar_DescricaoSoComEspacos_ViraNula()
    {
        var coluna = await NovaColunaAsync();

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes",
            new { nome = "Estudar", cor = 1, descricao = "   " });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(criado);
        Assert.Null(criado.Descricao);
    }

    [Fact(DisplayName = "Criar: novos cartões entram no fim, na ordem de criação")]
    public async Task Criar_VariosCartoes_AparecemNaOrdemDeCriacao()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");

        await Client.CriarCartaoAsync(coluna.Id, "Primeiro");
        await Client.CriarCartaoAsync(coluna.Id, "Segundo");
        await Client.CriarCartaoAsync(coluna.Id, "Terceiro");

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        var cartoes = aberto.Colunas.Single().Cartoes;
        Assert.Equal(new[] { "Primeiro", "Segundo", "Terceiro" }, cartoes.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Criar: coluna inexistente devolve 404")]
    public async Task Criar_ColunaInexistente_Retorna404()
    {
        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{IdInexistente}/cartoes", new { nome = "Estudar", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: nome repetido na mesma coluna devolve 409")]
    public async Task Criar_NomeDuplicadoNaMesmaColuna_Retorna409()
    {
        var coluna = await NovaColunaAsync();
        await Client.CriarCartaoAsync(coluna.Id, "Estudar");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes", new { nome = "Estudar", cor = 3 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: mesmo nome em colunas diferentes é permitido")]
    public async Task Criar_MesmoNomeEmOutraColuna_Retorna201()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var aFazer = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var fazendo = await Client.CriarColunaAsync(quadro.Id, "Fazendo");
        await Client.CriarCartaoAsync(aFazer.Id, "Estudar");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{fazendo.Id}/cartoes", new { nome = "Estudar", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: nome vazio devolve 400")]
    public async Task Criar_NomeVazio_Retorna400()
    {
        var coluna = await NovaColunaAsync();

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes", new { nome = "", cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Editar ----------

    [Fact(DisplayName = "Editar: altera nome, cor e descrição e mantém posição e coluna")]
    public async Task Editar_ComDadosValidos_Retorna200EMantemPosicaoEColuna()
    {
        var coluna = await NovaColunaAsync();
        var cartao = await Client.CriarCartaoAsync(coluna.Id, "Estudar", 1);

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{cartao.Id}",
            new { nome = "Estudar C#", cor = 4, descricao = "Capítulo 3" });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(editado);
        Assert.Equal("Estudar C#", editado.Nome);
        Assert.Equal(4, editado.Cor);
        Assert.Equal("Capítulo 3", editado.Descricao);
        Assert.Equal(cartao.Posicao, editado.Posicao);
        Assert.Equal(cartao.ColunaId, editado.ColunaId);
    }

    [Fact(DisplayName = "Editar: sem descrição no corpo apaga a descrição existente (PUT substitui)")]
    public async Task Editar_SemDescricaoNoCorpo_ApagaADescricao()
    {
        var coluna = await NovaColunaAsync();
        var cartao = await Client.CriarCartaoAsync(coluna.Id, "Estudar", 1, "Capítulo 3");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{cartao.Id}", new { nome = "Estudar", cor = 1 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(editado);
        Assert.Null(editado.Descricao);
    }

    [Fact(DisplayName = "Editar: nome de outro cartão da mesma coluna devolve 409")]
    public async Task Editar_NomeDeOutroCartaoDaColuna_Retorna409()
    {
        var coluna = await NovaColunaAsync();
        await Client.CriarCartaoAsync(coluna.Id, "Estudar");
        var lavar = await Client.CriarCartaoAsync(coluna.Id, "Lavar louça");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{lavar.Id}", new { nome = "Estudar", cor = 1 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: cartão inexistente devolve 404")]
    public async Task Editar_CartaoInexistente_Retorna404()
    {
        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{IdInexistente}", new { nome = "Qualquer", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ---------- Apagar ----------

    [Fact(DisplayName = "Apagar: devolve 204 e remove só o cartão apagado")]
    public async Task Apagar_CartaoExistente_Retorna204ERemoveSoEle()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var estudar = await Client.CriarCartaoAsync(coluna.Id, "Estudar");
        await Client.CriarCartaoAsync(coluna.Id, "Lavar louça");

        var resposta = await Client.DeleteAsync($"/api/v1/cartoes/{estudar.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(new[] { "Lavar louça" }, aberto.Colunas.Single().Cartoes.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Apagar: cartão inexistente devolve 404")]
    public async Task Apagar_CartaoInexistente_Retorna404()
    {
        var resposta = await Client.DeleteAsync($"/api/v1/cartoes/{IdInexistente}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
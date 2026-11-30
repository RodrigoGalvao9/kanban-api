using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Colunas;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class ColunasTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // ---------- Criar ----------

    [Fact(DisplayName = "Criar: com dados válidos devolve 201 com os dados da coluna")]
    public async Task Criar_ComDadosValidos_Retorna201()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}/colunas", new { nome = "A fazer", cor = 2 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(criada);
        Assert.True(criada.Id > 0);
        Assert.Equal(quadro.Id, criada.QuadroId);
        Assert.Equal("A fazer", criada.Nome);
        Assert.Equal(2, criada.Cor);
    }

    [Fact(DisplayName = "Criar: novas colunas entram no fim, na ordem de criação")]
    public async Task Criar_VariasColunas_AparecemNaOrdemDeCriacao()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        await Client.CriarColunaAsync(quadro.Id, "A fazer");
        await Client.CriarColunaAsync(quadro.Id, "Fazendo");
        await Client.CriarColunaAsync(quadro.Id, "Feito");

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(new[] { "A fazer", "Fazendo", "Feito" }, aberto.Colunas.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Criar: quadro inexistente devolve 404")]
    public async Task Criar_QuadroInexistente_Retorna404()
    {
        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{IdInexistente}/colunas", new { nome = "A fazer", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: nome repetido no mesmo quadro devolve 409")]
    public async Task Criar_NomeDuplicadoNoMesmoQuadro_Retorna409()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        await Client.CriarColunaAsync(quadro.Id, "A fazer");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}/colunas", new { nome = "A fazer", cor = 3 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: mesmo nome em quadros diferentes é permitido")]
    public async Task Criar_MesmoNomeEmOutroQuadro_Retorna201()
    {
        var trabalho = await Client.CriarQuadroAsync("Trabalho");
        var estudos = await Client.CriarQuadroAsync("Estudos");
        await Client.CriarColunaAsync(trabalho.Id, "A fazer");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{estudos.Id}/colunas", new { nome = "A fazer", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact(DisplayName = "Criar: nome vazio devolve 400")]
    public async Task Criar_NomeVazio_Retorna400()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}/colunas", new { nome = "", cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Editar ----------

    [Fact(DisplayName = "Editar: altera nome e cor e mantém a posição")]
    public async Task Editar_ComDadosValidos_Retorna200EMantemPosicao()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer", 1);

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}", new { nome = "Backlog", cor = 4 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editada = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(editada);
        Assert.Equal(coluna.Id, editada.Id);
        Assert.Equal("Backlog", editada.Nome);
        Assert.Equal(4, editada.Cor);
        Assert.Equal(coluna.Posicao, editada.Posicao);
        Assert.Equal(coluna.QuadroId, editada.QuadroId);
    }

    [Fact(DisplayName = "Editar: manter o próprio nome e mudar só a cor devolve 200")]
    public async Task Editar_MantendoOProprioNome_Retorna200()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer", 1);

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}", new { nome = "A fazer", cor = 3 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: nome de outra coluna do mesmo quadro devolve 409")]
    public async Task Editar_NomeDeOutraColunaDoMesmoQuadro_Retorna409()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var fazendo = await Client.CriarColunaAsync(quadro.Id, "Fazendo");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{fazendo.Id}", new { nome = "A fazer", cor = 1 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: nome que só existe em coluna de outro quadro devolve 200")]
    public async Task Editar_NomeDeColunaDeOutroQuadro_Retorna200()
    {
        var trabalho = await Client.CriarQuadroAsync("Trabalho");
        var estudos = await Client.CriarQuadroAsync("Estudos");
        await Client.CriarColunaAsync(trabalho.Id, "Fazendo");
        var coluna = await Client.CriarColunaAsync(estudos.Id, "A fazer");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}", new { nome = "Fazendo", cor = 1 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: coluna inexistente devolve 404")]
    public async Task Editar_ColunaInexistente_Retorna404()
    {
        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/colunas/{IdInexistente}", new { nome = "Qualquer", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ---------- Apagar ----------

    [Fact(DisplayName = "Apagar: devolve 204 e remove só a coluna apagada")]
    public async Task Apagar_ColunaExistente_Retorna204ERemoveSoEla()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var aFazer = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        await Client.CriarColunaAsync(quadro.Id, "Fazendo");

        var resposta = await Client.DeleteAsync($"/api/v1/colunas/{aFazer.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        Assert.Equal(new[] { "Fazendo" }, aberto.Colunas.Select(c => c.Nome));
    }

    [Fact(DisplayName = "Apagar: coluna inexistente devolve 404")]
    public async Task Apagar_ColunaInexistente_Retorna404()
    {
        var resposta = await Client.DeleteAsync($"/api/v1/colunas/{IdInexistente}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
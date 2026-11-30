using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Quadros;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class QuadrosTests : ApiTestBase
{
    private const int IdInexistente = 999_999;

    // ---------- Listar ----------

    [Fact(DisplayName = "Listar: sem quadros devolve 200 e lista vazia")]
    public async Task Listar_SemQuadros_Retorna200ComListaVazia()
    {
        var resposta = await Client.GetAsync("/api/v1/quadros");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var quadros = await resposta.Content.ReadFromJsonAsync<List<QuadroResposta>>();
        Assert.NotNull(quadros);
        Assert.Empty(quadros);
    }

    [Fact(DisplayName = "Listar: devolve os quadros ordenados por nome")]
    public async Task Listar_ComVariosQuadros_RetornaOrdenadosPorNome()
    {
        // Criados fora de ordem de propósito
        await Client.CriarQuadroAsync("Trabalho");
        await Client.CriarQuadroAsync("Casa");
        await Client.CriarQuadroAsync("Estudos");

        var quadros = await Client.GetFromJsonAsync<List<QuadroResposta>>("/api/v1/quadros");

        Assert.NotNull(quadros);
        Assert.Equal(new[] { "Casa", "Estudos", "Trabalho" }, quadros.Select(q => q.Nome));
    }

    // ---------- Criar ----------

    [Fact(DisplayName = "Criar: com dados válidos devolve 201 e o quadro pode ser aberto")]
    public async Task Criar_ComDadosValidos_Retorna201EOQuadroPodeSerAberto()
    {
        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(criado);
        Assert.True(criado.Id > 0);
        Assert.Equal("Trabalho", criado.Nome);
        Assert.Equal(1, criado.Cor);

        var abrir = await Client.GetAsync($"/api/v1/quadros/{criado.Id}");
        Assert.Equal(HttpStatusCode.OK, abrir.StatusCode);
    }

    [Fact(DisplayName = "Criar: nome já existente devolve 409 com mensagem de erro")]
    public async Task Criar_NomeDuplicado_Retorna409()
    {
        await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", new { nome = "Trabalho", cor = 2 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.Equal(409, erro.Status);
        Assert.False(string.IsNullOrWhiteSpace(erro.Detail));
    }

    [Fact(DisplayName = "Criar: nome vazio devolve 400")]
    public async Task Criar_NomeVazio_Retorna400()
    {
        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", new { nome = "", cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Abrir ----------

    [Fact(DisplayName = "Abrir: quadro existente devolve 200 com a lista de colunas vazia")]
    public async Task Abrir_QuadroExistenteSemColunas_Retorna200()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho", 3);

        var resposta = await Client.GetAsync($"/api/v1/quadros/{quadro.Id}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var aberto = await resposta.Content.ReadFromJsonAsync<QuadroCompletoResposta>();
        Assert.NotNull(aberto);
        Assert.Equal(quadro.Id, aberto.Id);
        Assert.Equal("Trabalho", aberto.Nome);
        Assert.Equal(3, aberto.Cor);
        Assert.Empty(aberto.Colunas);
    }

    [Fact(DisplayName = "Abrir: quadro inexistente devolve 404")]
    public async Task Abrir_QuadroInexistente_Retorna404()
    {
        var resposta = await Client.GetAsync($"/api/v1/quadros/{IdInexistente}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.Equal(404, erro.Status);
    }

    // ---------- Editar ----------

    [Fact(DisplayName = "Editar: altera nome e cor e devolve 200")]
    public async Task Editar_ComDadosValidos_Retorna200EPersiste()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho", 1);

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}", new { nome = "Trabalho 2", cor = 3 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var editado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(editado);
        Assert.Equal(quadro.Id, editado.Id);
        Assert.Equal("Trabalho 2", editado.Nome);
        Assert.Equal(3, editado.Cor);

        // A mudança foi gravada de verdade?
        var aberto = await Client.GetFromJsonAsync<QuadroCompletoResposta>($"/api/v1/quadros/{quadro.Id}");
        Assert.NotNull(aberto);
        Assert.Equal("Trabalho 2", aberto.Nome);
        Assert.Equal(3, aberto.Cor);
    }

    [Fact(DisplayName = "Editar: manter o próprio nome e mudar só a cor devolve 200")]
    public async Task Editar_MantendoOProprioNome_Retorna200()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho", 1);

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}", new { nome = "Trabalho", cor = 4 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: nome que já pertence a outro quadro devolve 409")]
    public async Task Editar_NomeDeOutroQuadro_Retorna409()
    {
        await Client.CriarQuadroAsync("Trabalho");
        var estudos = await Client.CriarQuadroAsync("Estudos");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/quadros/{estudos.Id}", new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: quadro inexistente devolve 404")]
    public async Task Editar_QuadroInexistente_Retorna404()
    {
        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/quadros/{IdInexistente}", new { nome = "Qualquer", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ---------- Apagar ----------

    [Fact(DisplayName = "Apagar: quadro existente devolve 204 e ele deixa de existir")]
    public async Task Apagar_QuadroExistente_Retorna204()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.DeleteAsync($"/api/v1/quadros/{quadro.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        var abrir = await Client.GetAsync($"/api/v1/quadros/{quadro.Id}");
        Assert.Equal(HttpStatusCode.NotFound, abrir.StatusCode);
    }

    [Fact(DisplayName = "Apagar: quadro inexistente devolve 404")]
    public async Task Apagar_QuadroInexistente_Retorna404()
    {
        var resposta = await Client.DeleteAsync($"/api/v1/quadros/{IdInexistente}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
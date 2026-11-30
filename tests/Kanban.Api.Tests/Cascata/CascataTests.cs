using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Cascata;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
public class CascataTests : ApiTestBase
{
    [Fact(DisplayName = "Apagar quadro: as colunas dele também deixam de existir")]
    public async Task ApagarQuadro_ApagaAsColunas()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");

        await Client.DeleteAsync($"/api/v1/quadros/{quadro.Id}");

        var resposta = await Client.DeleteAsync($"/api/v1/colunas/{coluna.Id}");
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Apagar quadro: os cartões das colunas dele também deixam de existir")]
    public async Task ApagarQuadro_ApagaOsCartoes()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var cartao = await Client.CriarCartaoAsync(coluna.Id, "Estudar");

        await Client.DeleteAsync($"/api/v1/quadros/{quadro.Id}");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{cartao.Id}", new { nome = "Estudar", cor = 1 });
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "Apagar coluna: os cartões dela deixam de existir e os de outras colunas ficam")]
    public async Task ApagarColuna_ApagaSoOsSeusCartoes()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var aFazer = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var fazendo = await Client.CriarColunaAsync(quadro.Id, "Fazendo");
        var cartaoApagado = await Client.CriarCartaoAsync(aFazer.Id, "Estudar");
        await Client.CriarCartaoAsync(fazendo.Id, "Lavar louça");

        await Client.DeleteAsync($"/api/v1/colunas/{aFazer.Id}");

        var resposta = await Client.PutAsJsonAsync(
            $"/api/v1/cartoes/{cartaoApagado.Id}", new { nome = "Estudar", cor = 1 });
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);

        var aberto = await Client.AbrirQuadroAsync(quadro.Id);
        var restante = Assert.Single(aberto.Colunas);
        Assert.Equal("Fazendo", restante.Nome);
        Assert.Equal(new[] { "Lavar louça" }, restante.Cartoes.Select(c => c.Nome));
    }
}
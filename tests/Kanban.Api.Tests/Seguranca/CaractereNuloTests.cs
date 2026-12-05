using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// O PostgreSQL recusa o caractere nulo (U+0000) em texto. A API precisa barrar na entrada (400),
// senão o erro do banco viraria 500.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
public class CaractereNuloTests : ApiTestBase
{
    private const string ComNulo = "a\0b";

    [Fact(DisplayName = "Quadro: nome com caractere nulo devolve 400")]
    public async Task CriarQuadro_NomeComNulo_Retorna400()
    {
        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", new { nome = ComNulo, cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Quadro: editar com nome com caractere nulo devolve 400")]
    public async Task EditarQuadro_NomeComNulo_Retorna400()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.PutAsJsonAsync($"/api/v1/quadros/{quadro.Id}", new { nome = ComNulo, cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Coluna: nome com caractere nulo devolve 400")]
    public async Task CriarColuna_NomeComNulo_Retorna400()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/quadros/{quadro.Id}/colunas", new { nome = ComNulo, cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Cartão: nome com caractere nulo devolve 400")]
    public async Task CriarCartao_NomeComNulo_Retorna400()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes", new { nome = ComNulo, cor = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Cartão: descrição com caractere nulo devolve 400")]
    public async Task CriarCartao_DescricaoComNulo_Retorna400()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");

        var resposta = await Client.PostAsJsonAsync(
            $"/api/v1/colunas/{coluna.Id}/cartoes", new { nome = "Tarefa", cor = 1, descricao = ComNulo });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}

#pragma warning disable xUnit1026

using System.Net;
using System.Text;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "EntradaMalformada")]
public class IdsNaRotaTests : IClassFixture<KanbanApiFixture>
{
    private const string Valido = """{ "nome": "Valido", "cor": 1 }""";

    private readonly HttpClient _client;

    public IdsNaRotaTests(KanbanApiFixture fabrica)
    {
        _client = fabrica.CriarSessao().Cliente;
    }

    public static IEnumerable<object[]> Casos()
    {
        var endpoints = new (string Metodo, string Rota, string? Corpo)[]
        {
            ("GET", "/api/v1/quadros/{id}", null),
            ("PUT", "/api/v1/quadros/{id}", Valido),
            ("DELETE", "/api/v1/quadros/{id}", null),
            ("POST", "/api/v1/quadros/{id}/colunas", Valido),
            ("PUT", "/api/v1/colunas/{id}", Valido),
            ("PATCH", "/api/v1/colunas/{id}/posicao", "{}"),
            ("DELETE", "/api/v1/colunas/{id}", null),
            ("POST", "/api/v1/colunas/{id}/cartoes", Valido),
            ("PUT", "/api/v1/cartoes/{id}", Valido),
            ("PATCH", "/api/v1/cartoes/{id}/posicao", """{ "colunaDestinoId": 1 }"""),
            ("DELETE", "/api/v1/cartoes/{id}", null)
        };

        var ids = new[]
        {
            "-1", "0", "abc", "1.5", "99999999999", "2147483647", "2147483648",
            "%27%20OR%201%3D1" // ' OR 1=1
        };

        foreach (var (metodo, rota, corpo) in endpoints)
            foreach (var id in ids)
                yield return new object[] { metodo, rota, corpo!, id };
    }

    [Theory(DisplayName = "Id inválido ou inexistente na rota devolve 404, nunca 500")]
    [MemberData(nameof(Casos))]
    public async Task IdInvalido_Retorna404(string metodo, string rota, string? corpo, string id)
    {
        var requisicao = new HttpRequestMessage(new HttpMethod(metodo), rota.Replace("{id}", id));
        if (corpo is not null)
            requisicao.Content = new StringContent(corpo, Encoding.UTF8, "application/json");

        var resposta = await _client.SendAsync(requisicao);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "EntradaMalformada")]
public class IdsNoCorpoTests : IClassFixture<KanbanApiFixture>
{
    private readonly HttpClient _client;

    public IdsNoCorpoTests(KanbanApiFixture fabrica)
    {
        _client = fabrica.CriarSessao().Cliente;
    }

    public static IEnumerable<object[]> Casos()
    {
        var valoresDeId = new[] { "\"abc\"", "1.5", "99999999999", "true", "[1]" };

        // Mover coluna: ids de referência com tipo ou tamanho inválido
        foreach (var campo in new[] { "colunaAnteriorId", "colunaPosteriorId" })
            foreach (var valor in valoresDeId)
                yield return new object[]
                    { "colunas", "{ \"" + campo + "\": " + valor + " }", $"{campo} = {valor}" };

        // Mover cartão: coluna de destino inválida (inclui 0 e negativo, barrados por [Range])
        foreach (var valor in valoresDeId.Concat(new[] { "-1", "0" }))
            yield return new object[]
                { "cartoes", "{ \"colunaDestinoId\": " + valor + " }", $"colunaDestinoId = {valor}" };

        // Mover cartão: ids de referência com tipo ou tamanho inválido
        foreach (var campo in new[] { "cartaoAnteriorId", "cartaoPosteriorId" })
            foreach (var valor in valoresDeId)
                yield return new object[]
                {
                "cartoes",
                "{ \"colunaDestinoId\": 1, \"" + campo + "\": " + valor + " }",
                $"{campo} = {valor}"
                };
    }

    [Theory(DisplayName = "Id com tipo ou valor inválido no corpo do Mover devolve 400")]
    [MemberData(nameof(Casos))]
    public async Task IdInvalidoNoCorpo_Retorna400(string recurso, string corpo, string descricao)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/{recurso}/1/posicao")
        {
            Content = new StringContent(corpo, Encoding.UTF8, "application/json")
        };

        var resposta = await _client.SendAsync(requisicao);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "EntradaMalformada")]
public class RotasEMetodosTests : IClassFixture<KanbanApiFixture>
{
    private readonly HttpClient _client;

    public RotasEMetodosTests(KanbanApiFixture fabrica)
    {
        _client = fabrica.CriarSessao().Cliente;
    }

    [Theory(DisplayName = "Método HTTP que a rota não aceita devolve 405")]
    [InlineData("PATCH", "/api/v1/quadros")]
    [InlineData("PUT", "/api/v1/quadros")]
    [InlineData("DELETE", "/api/v1/quadros")]
    [InlineData("POST", "/api/v1/quadros/1")]
    [InlineData("PATCH", "/api/v1/quadros/1")]
    [InlineData("GET", "/api/v1/quadros/1/colunas")]
    [InlineData("PUT", "/api/v1/quadros/1/colunas")]
    [InlineData("DELETE", "/api/v1/quadros/1/colunas")]
    [InlineData("GET", "/api/v1/colunas/1")]
    [InlineData("POST", "/api/v1/colunas/1")]
    [InlineData("PATCH", "/api/v1/colunas/1")]
    [InlineData("GET", "/api/v1/colunas/1/posicao")]
    [InlineData("PUT", "/api/v1/colunas/1/posicao")]
    [InlineData("GET", "/api/v1/colunas/1/cartoes")]
    [InlineData("PUT", "/api/v1/colunas/1/cartoes")]
    [InlineData("GET", "/api/v1/cartoes/1")]
    [InlineData("POST", "/api/v1/cartoes/1")]
    [InlineData("PATCH", "/api/v1/cartoes/1")]
    [InlineData("GET", "/api/v1/cartoes/1/posicao")]
    [InlineData("PUT", "/api/v1/cartoes/1/posicao")]
    public async Task MetodoNaoPermitido_Retorna405(string metodo, string rota)
    {
        var resposta = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, resposta.StatusCode);
    }

    [Theory(DisplayName = "Rota que não existe devolve 404")]
    [InlineData("GET", "/")]
    [InlineData("GET", "/api/v1/quadro")]
    [InlineData("GET", "/api/v2/quadros")]
    [InlineData("GET", "/api/v1/quadros/1/colunas/1")]
    public async Task RotaInexistente_Retorna404(string metodo, string rota)
    {
        var resposta = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
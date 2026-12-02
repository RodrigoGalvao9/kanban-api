using System.Net;
using System.Text;
using System.Text.Json;
using Kanban.Api.Tests.Support;

namespace Kanban.Api.Tests.Particionamento;

public abstract class ParticionamentoBase : ApiTestBase
{
    protected static readonly string[] Recursos = { "quadro", "coluna", "cartao" };
    protected static readonly string[] Operacoes = { "criar", "editar" };

    // ---------- Geração dos casos ----------

    protected static object[] Caso(params object?[] valores) => valores!;

    protected static IEnumerable<object[]> PorRecursoEOperacao(params object[][] casos)
    {
        foreach (var recurso in Recursos)
            foreach (var operacao in Operacoes)
                foreach (var caso in casos)
                    yield return new object[] { recurso, operacao }.Concat(caso).ToArray();
    }

    protected static IEnumerable<object[]> PorOperacao(params object[][] casos)
    {
        foreach (var operacao in Operacoes)
            foreach (var caso in casos)
                yield return new object[] { operacao }.Concat(caso).ToArray();
    }

    public static IEnumerable<object[]> Alvos()
    {
        foreach (var recurso in Recursos)
            foreach (var operacao in Operacoes)
                yield return new object[] { recurso, operacao };
    }

    // ---------- Envio ----------

    protected Task<HttpResponseMessage> EnviarAsync(string recurso, string operacao, string corpoJson) =>
    EnviarConteudoAsync(recurso, operacao,
        () => new StringContent(corpoJson, Encoding.UTF8, "application/json"));

    protected async Task<HttpResponseMessage> EnviarConteudoAsync(
        string recurso, string operacao, Func<HttpContent> criarConteudo)
    {
        var quadro = await Client.CriarQuadroAsync("Base");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "Base");
        var cartao = await Client.CriarCartaoAsync(coluna.Id, "Base");

        var (metodo, url) = (recurso, operacao) switch
        {
            ("quadro", "criar") => (HttpMethod.Post, "/api/v1/quadros"),
            ("quadro", "editar") => (HttpMethod.Put, $"/api/v1/quadros/{quadro.Id}"),
            ("coluna", "criar") => (HttpMethod.Post, $"/api/v1/quadros/{quadro.Id}/colunas"),
            ("coluna", "editar") => (HttpMethod.Put, $"/api/v1/colunas/{coluna.Id}"),
            ("cartao", "criar") => (HttpMethod.Post, $"/api/v1/colunas/{coluna.Id}/cartoes"),
            ("cartao", "editar") => (HttpMethod.Put, $"/api/v1/cartoes/{cartao.Id}"),
            _ => throw new ArgumentException($"Combinação desconhecida: {recurso}/{operacao}")
        };

        var requisicao = new HttpRequestMessage(metodo, url) { Content = criarConteudo() };
        return await Client.SendAsync(requisicao);
    }
    // ---------- Corpos e leitura ----------

    protected static string Corpo(object? nome, object? cor) =>
        JsonSerializer.Serialize(new { nome, cor });

    protected static string CorpoComDescricao(string? descricao) =>
        JsonSerializer.Serialize(new { nome = "Valido", cor = 1, descricao });

    protected static HttpStatusCode StatusDeSucesso(string operacao) =>
        operacao == "criar" ? HttpStatusCode.Created : HttpStatusCode.OK;

    protected static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        using var documento = JsonDocument.Parse(texto);
        return documento.RootElement.Clone();
    }

    protected static string? TextoOuNulo(JsonElement corpo, string propriedade)
    {
        var valor = corpo.GetProperty(propriedade);
        return valor.ValueKind == JsonValueKind.Null ? null : valor.GetString();
    }
}
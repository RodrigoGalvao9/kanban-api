using System.Net.Http.Headers;
using System.Text;
using Kanban.Api.Tests.Support;

namespace Kanban.Api.Tests.Seguranca;

public abstract class RespostasBase : ApiTestBase
{
    protected const string OrigemPermitida = "http://localhost:4200";

    protected RespostasBase(string ambiente = "Development", bool compartilharFabrica = true)
        : base(ambiente, compartilharFabrica) { }

    protected static string? Cabecalho(HttpResponseMessage resposta, string nome) =>
        resposta.Headers.TryGetValues(nome, out var valores) ? string.Join(",", valores) : null;

    protected static HttpContent Json(string corpo) =>
        new StringContent(corpo, Encoding.UTF8, "application/json");

    protected static HttpContent Bytes(string corpo, string tipo)
    {
        var conteudo = new ByteArrayContent(Encoding.UTF8.GetBytes(corpo));
        conteudo.Headers.ContentType = MediaTypeHeaderValue.Parse(tipo);
        return conteudo;
    }

    protected Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo, string url, string? origem, HttpContent? conteudo = null)
    {
        var requisicao = new HttpRequestMessage(metodo, url) { Content = conteudo };
        if (origem is not null)
            requisicao.Headers.TryAddWithoutValidation("Origin", origem);
        return Client.SendAsync(requisicao);
    }

    // Cenários que cobrem sucesso e cada família de erro: (nome, status esperado)
    public static IEnumerable<object[]> Cenarios() => new[]
    {
        new object[] { "listar", 200 },
        new object[] { "criar", 201 },
        new object[] { "validacao", 400 },
        new object[] { "json-quebrado", 400 },
        new object[] { "inexistente", 404 },
        new object[] { "duplicado", 409 },
        new object[] { "tipo-nao-suportado", 415 },
        new object[] { "metodo-nao-permitido", 405 }
    };

    protected async Task<HttpResponseMessage> ProvocarAsync(string cenario, string? origem)
    {
        const string QuadroValido = """{ "nome": "Q", "cor": 1 }""";

        switch (cenario)
        {
            case "listar":
                return await EnviarAsync(HttpMethod.Get, "/api/v1/quadros", origem);
            case "criar":
                return await EnviarAsync(HttpMethod.Post, "/api/v1/quadros", origem, Json(QuadroValido));
            case "validacao":
                return await EnviarAsync(HttpMethod.Post, "/api/v1/quadros", origem,
                    Json("""{ "nome": "", "cor": 1 }"""));
            case "json-quebrado":
                return await EnviarAsync(HttpMethod.Post, "/api/v1/quadros", origem, Json("{"));
            case "inexistente":
                return await EnviarAsync(HttpMethod.Get, "/api/v1/quadros/999999", origem);
            case "duplicado":
                await Client.CriarQuadroAsync("Q");
                return await EnviarAsync(HttpMethod.Post, "/api/v1/quadros", origem, Json(QuadroValido));
            case "tipo-nao-suportado":
                return await EnviarAsync(HttpMethod.Post, "/api/v1/quadros", origem,
                    Bytes(QuadroValido, "text/plain"));
            case "metodo-nao-permitido":
                return await EnviarAsync(new HttpMethod("PATCH"), "/api/v1/quadros", origem, Json("{}"));
            default:
                throw new ArgumentException($"Cenário desconhecido: {cenario}");
        }
    }
}
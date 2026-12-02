using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Cors")]
public class CorsOrigemPermitidaTests : RespostasBase
{
    [Theory(DisplayName = "Origem permitida: toda resposta, de sucesso ou de erro, devolve a origem exata, sem curinga nem credenciais")]
    [MemberData(nameof(Cenarios))]
    public async Task OrigemPermitida_RecebeOCabecalhoCors(string cenario, int statusEsperado)
    {
        var resposta = await ProvocarAsync(cenario, OrigemPermitida);

        Assert.Equal(statusEsperado, (int)resposta.StatusCode);
        Assert.Equal(OrigemPermitida, Cabecalho(resposta, "Access-Control-Allow-Origin"));
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Credentials"));
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Cors")]
public class CorsOrigemNegadaTests : RespostasBase
{
    public static IEnumerable<object[]> OrigensNegadas() => new[]
    {
        "http://localhost:9999",            // porta diferente
        "https://localhost:4200",           // esquema diferente
        "http://localhost:4200.evil.com",   // origem permitida como prefixo de outro domínio
        "http://evil.com",
        "null",                             // iframe isolado e arquivos locais
        "http://sub.localhost:4200",        // subdomínio
        "http://localhost"                  // sem porta
    }.Select(origem => new object[] { origem });

    [Theory(DisplayName = "Origem não permitida: a API responde, mas sem nenhum cabeçalho CORS (quem barra é o navegador)")]
    [MemberData(nameof(OrigensNegadas))]
    public async Task OrigemNegada_NaoRecebeCabecalhosCors(string origem)
    {
        var resposta = await EnviarAsync(HttpMethod.Get, "/api/v1/quadros", origem);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Credentials"));
    }

    [Theory(DisplayName = "Requisição 'simples' de origem negada (texto, formulário) é recusada com 415 e não grava nada")]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("multipart/form-data; boundary=x")]
    public async Task RequisicaoSimples_DeOrigemNegada_NaoGravaNada(string tipo)
    {
        var conteudo = tipo.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            ? MultipartValido()
            : Bytes("""{ "nome": "Invasor", "cor": 1 }""", tipo);

        var resposta = await EnviarAsync(
            HttpMethod.Post, "/api/v1/quadros", "http://evil.com",
            conteudo);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, resposta.StatusCode);
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));

        var quadros = await Client.GetFromJsonAsync<List<QuadroResposta>>("/api/v1/quadros");
        Assert.NotNull(quadros);
        Assert.Empty(quadros);
    }

    private static HttpContent MultipartValido()
    {
        var conteudo = new MultipartFormDataContent();
        conteudo.Add(new StringContent("Invasor"), "nome");
        conteudo.Add(new StringContent("1"), "cor");
        return conteudo;
    }

    [Fact(DisplayName = "Sem cabeçalho Origin (mesma origem, curl), nenhum cabeçalho CORS é enviado")]
    public async Task SemOrigin_NaoRecebeCabecalhosCors()
    {
        var resposta = await EnviarAsync(HttpMethod.Get, "/api/v1/quadros", origem: null);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Cors")]
public class PreflightTests : RespostasBase
{
    public static IEnumerable<object[]> Rotas() => new[]
    {
        new object[] { "POST", "/api/v1/quadros" },
        new object[] { "PUT", "/api/v1/quadros/1" },
        new object[] { "DELETE", "/api/v1/quadros/1" },
        new object[] { "POST", "/api/v1/quadros/1/colunas" },
        new object[] { "PUT", "/api/v1/colunas/1" },
        new object[] { "PATCH", "/api/v1/colunas/1/posicao" },
        new object[] { "DELETE", "/api/v1/colunas/1" },
        new object[] { "POST", "/api/v1/colunas/1/cartoes" },
        new object[] { "PUT", "/api/v1/cartoes/1" },
        new object[] { "PATCH", "/api/v1/cartoes/1/posicao" },
        new object[] { "DELETE", "/api/v1/cartoes/1" }
    };

    private Task<HttpResponseMessage> PreflightAsync(string url, string origem, string metodo)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Options, url);
        requisicao.Headers.TryAddWithoutValidation("Origin", origem);
        requisicao.Headers.TryAddWithoutValidation("Access-Control-Request-Method", metodo);
        requisicao.Headers.TryAddWithoutValidation("Access-Control-Request-Headers", "content-type");
        return Client.SendAsync(requisicao);
    }

    [Theory(DisplayName = "Preflight de origem permitida é aceito e autoriza o método e o cabeçalho content-type")]
    [MemberData(nameof(Rotas))]
    public async Task Preflight_Permitido(string metodo, string url)
    {
        var resposta = await PreflightAsync(url, OrigemPermitida, metodo);

        Assert.InRange((int)resposta.StatusCode, 200, 299);
        Assert.Equal(OrigemPermitida, Cabecalho(resposta, "Access-Control-Allow-Origin"));

        var metodos = Cabecalho(resposta, "Access-Control-Allow-Methods") ?? string.Empty;
        Assert.True(
            metodos == "*" || metodos.Split(',').Select(m => m.Trim()).Contains(metodo),
            $"Allow-Methods devolvido: '{metodos}'");

        var cabecalhos = Cabecalho(resposta, "Access-Control-Allow-Headers") ?? string.Empty;
        Assert.True(
            cabecalhos == "*" ||
            cabecalhos.Split(',').Select(h => h.Trim()).Contains("content-type", StringComparer.OrdinalIgnoreCase),
            $"Allow-Headers devolvido: '{cabecalhos}'");
    }

    [Theory(DisplayName = "Preflight de origem não permitida não recebe autorização nenhuma")]
    [InlineData("http://evil.com")]
    [InlineData("http://localhost:9999")]
    public async Task Preflight_Negado(string origem)
    {
        var resposta = await PreflightAsync("/api/v1/quadros/1", origem, "PUT");

        Assert.True((int)resposta.StatusCode < 500);
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));
        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Methods"));
    }

    [Fact(DisplayName = "Preflight não executa a ação: um OPTIONS de DELETE ou POST não apaga nem cria nada")]
    public async Task Preflight_NaoExecutaAAcao()
    {
        var quadro = await Client.CriarQuadroAsync("Existente");

        await PreflightAsync($"/api/v1/quadros/{quadro.Id}", OrigemPermitida, "DELETE");
        await PreflightAsync("/api/v1/quadros", OrigemPermitida, "POST");

        var quadros = await Client.GetFromJsonAsync<List<QuadroResposta>>("/api/v1/quadros");
        Assert.NotNull(quadros);
        Assert.Equal(new[] { "Existente" }, quadros.Select(q => q.Nome));
    }
}
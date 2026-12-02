#pragma warning disable xUnit1026 

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Kanban.Api.Tests.Particionamento;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "EntradaMalformada")]
public class EntradaMalformadaHttpTests : ParticionamentoBase
{
    private const string Valido = """{ "nome": "Valido", "cor": 1 }""";

    private static HttpContent Conteudo(string corpo, string? tipo)
    {
        var conteudo = new ByteArrayContent(Encoding.UTF8.GetBytes(corpo));
        conteudo.Headers.ContentType = tipo is null ? null : MediaTypeHeaderValue.Parse(tipo);
        return conteudo;
    }

    // ---------- Content-Type não suportado ----------

    public static IEnumerable<object[]> TiposNaoSuportados() => PorRecursoEOperacao(
        Caso("text/plain", "text/plain"),
        Caso("application/xml", "application/xml"),
        Caso("formulário (x-www-form-urlencoded)", "application/x-www-form-urlencoded"),
        Caso("sem Content-Type", null));

    [Theory(DisplayName = "Content-Type que a API não lê devolve 415")]
    [MemberData(nameof(TiposNaoSuportados))]
    public async Task TipoNaoSuportado_Retorna415(
        string recurso, string operacao, string classe, string? tipo)
    {
        var resposta = await EnviarConteudoAsync(recurso, operacao, () => Conteudo(Valido, tipo));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, resposta.StatusCode);
    }

    // ---------- Content-Type aceito (caracterização) ----------

    public static IEnumerable<object[]> TiposAceitos() => PorRecursoEOperacao(
        Caso("application/json com charset", "application/json; charset=utf-8"),
        Caso("text/json", "text/json"),
        Caso("sufixo +json (application/vnd.kanban+json)", "application/vnd.kanban+json"));

    [Theory(DisplayName = "Caracterização: variações de JSON no Content-Type são aceitas")]
    [MemberData(nameof(TiposAceitos))]
    public async Task TipoAceito_FuncionaNormalmente(
        string recurso, string operacao, string classe, string tipo)
    {
        var resposta = await EnviarConteudoAsync(recurso, operacao, () => Conteudo(Valido, tipo));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
    }

    // ---------- Corpo muito grande ----------

    [Theory(DisplayName = "Nome de 2 milhões de caracteres devolve 400, sem erro 500")]
    [MemberData(nameof(Alvos))]
    public async Task CorpoGrande_Retorna400(string recurso, string operacao)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(new string('a', 2_000_000), 1));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Texto hostil (caracterização: o que importa é não dar 500) ----------

    public static IEnumerable<object[]> TextosHostis() => PorRecursoEOperacao(
        Caso("caractere nulo no meio", """{ "nome": "a\u0000b", "cor": 1 }"""),
        Caso("sobrescrita de direção (RTL override)", """{ "nome": "\u202eabc", "cor": 1 }"""),
        Caso("substituto UTF-16 solto", """{ "nome": "\ud800", "cor": 1 }"""),
        Caso("espaço de largura zero", """{ "nome": "\u200b", "cor": 1 }"""),
        Caso("quebra de linha CRLF", """{ "nome": "a\r\nb", "cor": 1 }"""),
        Caso("caractere de controle (sino)", """{ "nome": "\u0007", "cor": 1 }"""));

    [Theory(DisplayName = "Texto hostil no nome nunca causa erro 500, nem ao gravar nem ao ler depois")]
    [MemberData(nameof(TextosHostis))]
    public async Task TextoHostil_NaoCausaErro500(
        string recurso, string operacao, string classe, string corpo)
    {
        var resposta = await EnviarAsync(recurso, operacao, corpo);

        Assert.True((int)resposta.StatusCode < 500, $"Resposta inesperada: {(int)resposta.StatusCode}");

        // O que ficou gravado (se algo ficou) não pode quebrar as leituras
        var lista = await Client.GetAsync("/api/v1/quadros");
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        var quadros = await lista.Content.ReadFromJsonAsync<List<QuadroResposta>>();
        Assert.NotNull(quadros);
        foreach (var quadro in quadros)
        {
            var aberto = await Client.GetAsync($"/api/v1/quadros/{quadro.Id}");
            Assert.Equal(HttpStatusCode.OK, aberto.StatusCode);
        }
    }
}
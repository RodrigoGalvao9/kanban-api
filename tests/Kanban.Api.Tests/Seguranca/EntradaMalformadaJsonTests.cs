#pragma warning disable xUnit1026

using System.Net;
using Kanban.Api.Tests.Particionamento;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "EntradaMalformada")]
public class EntradaMalformadaJsonTests : ParticionamentoBase
{
    // Pistas que um atacante usaria: tipos internos, posições do leitor, nomes de exceção
    private static readonly string[] MarcasDeVazamento =
        { "Kanban.Api", "System.", "LineNumber", "BytePositionInLine", "Exception", "StackTrace" };

    // ---------- Corpo quebrado ou de forma errada ----------

    public static IEnumerable<object[]> CorposQuebrados() => PorRecursoEOperacao(
        Caso("JSON incompleto", """{ "nome": "A", """),
        Caso("texto que não é JSON", "isto não é json"),
        Caso("array no lugar de objeto", "[]"),
        Caso("string no lugar de objeto", "\"texto\""),
        Caso("número no lugar de objeto", "42"),
        Caso("literal null", "null"),
        Caso("corpo vazio", ""),
        Caso("só espaços", "   "),
        Caso("vírgula sobrando no fim", """{ "nome": "A", "cor": 1, }"""),
        Caso("comentário dentro do JSON", """{ /* x */ "nome": "A", "cor": 1 }"""),
        Caso("aspas simples", "{ 'nome': 'A', 'cor': 1 }"),
        Caso("aninhamento de 1000 níveis",
            """{ "nome": """ + new string('[', 1000) + new string(']', 1000) + """, "cor": 1 }"""));

    [Theory(DisplayName = "JSON malformado ou de forma errada devolve 400")]
    [MemberData(nameof(CorposQuebrados))]
    public async Task CorpoQuebrado_Retorna400(
        string recurso, string operacao, string classe, string corpo)
    {
        var resposta = await EnviarAsync(recurso, operacao, corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Campos com tipo errado ----------

    public static IEnumerable<object[]> TiposErrados() => PorRecursoEOperacao(
        Caso("nome como número", "123", "1"),
        Caso("nome como booleano", "true", "1"),
        Caso("nome como array", """["a"]""", "1"),
        Caso("nome como objeto", """{ "x": 1 }""", "1"),
        Caso("cor nula", "\"Valido\"", "null"),
        Caso("cor como booleano", "\"Valido\"", "true"),
        Caso("cor como array", "\"Valido\"", "[1]"),
        Caso("cor como objeto", "\"Valido\"", """{ "x": 1 }"""));

    [Theory(DisplayName = "Campo com tipo de JSON errado devolve 400")]
    [MemberData(nameof(TiposErrados))]
    public async Task TipoErrado_Retorna400(
        string recurso, string operacao, string classe, string nome, string cor)
    {
        var corpo = "{ \"nome\": " + nome + ", \"cor\": " + cor + " }";

        var resposta = await EnviarAsync(recurso, operacao, corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Vazamento de detalhes internos ----------

    public static IEnumerable<object[]> CorposQueGeramMensagemDoLeitor() => PorRecursoEOperacao(
        Caso("enum recebendo texto", """{ "nome": "A", "cor": "azul" }"""),
        Caso("texto recebendo número", """{ "nome": 123, "cor": 1 }"""),
        Caso("JSON incompleto", """{ "nome": "A", """),
        Caso("número fora do intervalo do int", """{ "nome": "A", "cor": 99999999999 }"""));

    [Theory(DisplayName = "Erro de JSON inválido não vaza nomes de tipos nem posições internas")]
    [MemberData(nameof(CorposQueGeramMensagemDoLeitor))]
    public async Task ErroDeJson_NaoVazaDetalhesInternos(
        string recurso, string operacao, string classe, string corpo)
    {
        var resposta = await EnviarAsync(recurso, operacao, corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var texto = await resposta.Content.ReadAsStringAsync();
        foreach (var marca in MarcasDeVazamento)
            Assert.DoesNotContain(marca, texto, StringComparison.Ordinal);
    }
}
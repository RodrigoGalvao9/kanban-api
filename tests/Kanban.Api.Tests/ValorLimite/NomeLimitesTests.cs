#pragma warning disable xUnit1026

using System.Net;
using Kanban.Api.Tests.Particionamento;
using Xunit;

namespace Kanban.Api.Tests.ValorLimite;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "ValorLimite")]
public class NomeLimitesTests : ParticionamentoBase
{
    // O tamanho 0 (nome vazio) já é testado no particionamento.

    // ---------- Bordas de tamanho ----------

    public static IEnumerable<object[]> TamanhosAceitos() => PorRecursoEOperacao(
        Caso("mínimo (1)", 1),
        Caso("mínimo + 1 (2)", 2),
        Caso("máximo - 1 (249)", 249),
        Caso("máximo (250)", 250));

    [Theory(DisplayName = "Nome nas bordas aceitas (1, 2, 249 e 250 caracteres) é aceito sem ser cortado")]
    [MemberData(nameof(TamanhosAceitos))]
    public async Task Tamanho_Aceito(string recurso, string operacao, string borda, int tamanho)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(new string('a', tamanho), 1));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(tamanho, corpo.GetProperty("nome").GetString()!.Length);
    }

    public static IEnumerable<object[]> TamanhosRecusados() => PorRecursoEOperacao(
        Caso("máximo + 1 (251)", 251),
        Caso("máximo + 2 (252)", 252));

    [Theory(DisplayName = "Nome logo acima do limite (251 e 252 caracteres) devolve 400")]
    [MemberData(nameof(TamanhosRecusados))]
    public async Task Tamanho_Recusado(string recurso, string operacao, string borda, int tamanho)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(new string('a', tamanho), 1));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Caracterização: o limite vale para o texto bruto ----------

    public static IEnumerable<object[]> NomesComEspacosNasPontas() => PorRecursoEOperacao(
        Caso("248 úteis + 2 espaços = 250 brutos", 248, 2, true),
        Caso("249 úteis + 2 espaços = 251 brutos", 249, 2, false),
        Caso("250 úteis + 2 espaços = 252 brutos", 250, 2, false));

    [Theory(DisplayName = "Caracterização: o limite de 250 vale para o texto enviado, antes de remover os espaços das pontas")]
    [MemberData(nameof(NomesComEspacosNasPontas))]
    public async Task Limite_ValeParaOTextoBruto(
        string recurso, string operacao, string borda, int uteis, int espacos, bool aceito)
    {
        var enviado = new string('a', uteis) + new string(' ', espacos);

        var resposta = await EnviarAsync(recurso, operacao, Corpo(enviado, 1));

        if (aceito)
        {
            Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
            var corpo = await CorpoAsync(resposta);
            Assert.Equal(uteis, corpo.GetProperty("nome").GetString()!.Length);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        }
    }

    // ---------- Caracterização: o limite conta unidades UTF-16 ----------

    public static IEnumerable<object[]> NomesComEmoji() => PorRecursoEOperacao(
        Caso("125 emojis = 250 unidades UTF-16", 125, true),
        Caso("126 emojis = 252 unidades UTF-16", 126, false));

    [Theory(DisplayName = "Caracterização: o limite de 250 conta unidades UTF-16, então cada emoji vale 2")]
    [MemberData(nameof(NomesComEmoji))]
    public async Task Limite_ContaUnidadesUtf16(
        string recurso, string operacao, string borda, int quantidade, bool aceito)
    {
        var nome = string.Concat(Enumerable.Repeat("🚀", quantidade));

        var resposta = await EnviarAsync(recurso, operacao, Corpo(nome, 1));

        var esperado = aceito ? StatusDeSucesso(operacao) : HttpStatusCode.BadRequest;
        Assert.Equal(esperado, resposta.StatusCode);
    }
}
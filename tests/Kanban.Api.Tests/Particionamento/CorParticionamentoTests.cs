#pragma warning disable xUnit1026

using System.Net;
using Xunit;

namespace Kanban.Api.Tests.Particionamento;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "Particionamento")]
public class CorParticionamentoTests : ParticionamentoBase
{
    // ---------- Classe válida: o conjunto é finito, então testamos os quatro valores ----------

    public static IEnumerable<object[]> CoresValidas() => PorRecursoEOperacao(
        Caso("primeira cor", 1),
        Caso("segunda cor", 2),
        Caso("terceira cor", 3),
        Caso("quarta cor", 4));

    [Theory(DisplayName = "Cor válida (1 a 4) é aceita e devolvida igual")]
    [MemberData(nameof(CoresValidas))]
    public async Task CorValida_EAceita(string recurso, string operacao, string classe, int cor)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo("Valido", cor));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(cor, corpo.GetProperty("cor").GetInt32());
    }

    // ---------- Classes inválidas ----------

    public static IEnumerable<object[]> CoresInvalidas() => PorRecursoEOperacao(
        Caso("zero (logo abaixo da faixa)", 0),
        Caso("negativa", -1),
        Caso("logo acima da faixa", 5),
        Caso("muito acima da faixa", 99),
        Caso("texto em vez de número", "azul"));

    [Theory(DisplayName = "Cor fora de 1 a 4 (ou de tipo errado) devolve 400")]
    [MemberData(nameof(CoresInvalidas))]
    public async Task CorInvalida_Retorna400(string recurso, string operacao, string classe, object cor)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo("Valido", cor));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory(DisplayName = "Cor ausente no corpo devolve 400")]
    [MemberData(nameof(Alvos))]
    public async Task CorAusente_Retorna400(string recurso, string operacao)
    {
        var resposta = await EnviarAsync(recurso, operacao, """{ "nome": "Valido" }""");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
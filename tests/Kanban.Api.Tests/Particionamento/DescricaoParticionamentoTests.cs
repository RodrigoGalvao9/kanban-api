#pragma warning disable xUnit1026

using System.Net;
using Xunit;

namespace Kanban.Api.Tests.Particionamento;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "Particionamento")]
public class DescricaoParticionamentoTests : ParticionamentoBase
{
    // ---------- Classes válidas ----------

    public static IEnumerable<object[]> DescricoesValidas() => PorOperacao(
        Caso("texto simples", "Capítulo 3", "Capítulo 3"),
        Caso("com várias linhas", "linha 1\nlinha 2", "linha 1\nlinha 2"),
        Caso("com acentos e emoji", "Revisão  concluída", "Revisão  concluída"),
        Caso("com espaços nas pontas (removidos)", "  com bordas  ", "com bordas"),
        Caso("vazia (vira nula)", "", null),
        Caso("só espaços (vira nula)", "   ", null),
        Caso("só quebras e tabulação (vira nula)", "\n\t ", null),
        Caso("nula", null, null));

    [Theory(DisplayName = "Descrição válida é aceita; vazia ou em branco vira nula")]
    [MemberData(nameof(DescricoesValidas))]
    public async Task DescricaoValida_EAceita(
        string operacao, string classe, string? enviada, string? esperada)
    {
        var resposta = await EnviarAsync("cartao", operacao, CorpoComDescricao(enviada));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(esperada, TextoOuNulo(corpo, "descricao"));
    }

    [Theory(DisplayName = "Descrição omitida no corpo é aceita e fica nula")]
    [InlineData("criar")]
    [InlineData("editar")]
    public async Task DescricaoOmitida_EAceita(string operacao)
    {
        var resposta = await EnviarAsync("cartao", operacao, """{ "nome": "Valido", "cor": 1 }""");

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Null(TextoOuNulo(corpo, "descricao"));
    }

    // ---------- Classe inválida ----------

    public static IEnumerable<object[]> DescricoesLongas() => PorOperacao(
        Caso("muito acima do limite (3000 caracteres)", 3000));

    [Theory(DisplayName = "Descrição muito acima do limite de 2500 caracteres devolve 400")]
    [MemberData(nameof(DescricoesLongas))]
    public async Task DescricaoLonga_Retorna400(string operacao, string classe, int tamanho)
    {
        var resposta = await EnviarAsync("cartao", operacao, CorpoComDescricao(new string('x', tamanho)));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
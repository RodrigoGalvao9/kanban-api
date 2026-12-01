#pragma warning disable xUnit1026

using System.Net;
using Kanban.Api.Tests.Particionamento;
using Xunit;

namespace Kanban.Api.Tests.ValorLimite;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "ValorLimite")]
public class DescricaoLimitesTests : ParticionamentoBase
{
    public static IEnumerable<object[]> TamanhosAceitos() => PorOperacao(
        Caso("mínimo com conteúdo (1)", 1),
        Caso("máximo - 1 (2499)", 2499),
        Caso("máximo (2500)", 2500));

    [Theory(DisplayName = "Descrição nas bordas aceitas (1, 2499 e 2500 caracteres) é aceita sem ser cortada")]
    [MemberData(nameof(TamanhosAceitos))]
    public async Task Tamanho_Aceito(string operacao, string borda, int tamanho)
    {
        var resposta = await EnviarAsync("cartao", operacao, CorpoComDescricao(new string('x', tamanho)));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(tamanho, TextoOuNulo(corpo, "descricao")!.Length);
    }

    public static IEnumerable<object[]> TamanhosRecusados() => PorOperacao(
        Caso("máximo + 1 (2501)", 2501));

    [Theory(DisplayName = "Descrição logo acima do limite (2501 caracteres) devolve 400")]
    [MemberData(nameof(TamanhosRecusados))]
    public async Task Tamanho_Recusado(string operacao, string borda, int tamanho)
    {
        var resposta = await EnviarAsync("cartao", operacao, CorpoComDescricao(new string('x', tamanho)));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    public static IEnumerable<object[]> DescricoesComEspacosNasPontas() => PorOperacao(
        Caso("2498 úteis + 2 espaços = 2500 brutos", 2498, 2, true),
        Caso("2499 úteis + 2 espaços = 2501 brutos", 2499, 2, false));

    [Theory(DisplayName = "Caracterização: o limite de 2500 também vale para o texto enviado, antes de remover os espaços")]
    [MemberData(nameof(DescricoesComEspacosNasPontas))]
    public async Task Limite_ValeParaOTextoBruto(
        string operacao, string borda, int uteis, int espacos, bool aceito)
    {
        var enviada = new string('x', uteis) + new string(' ', espacos);

        var resposta = await EnviarAsync("cartao", operacao, CorpoComDescricao(enviada));

        if (aceito)
        {
            Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
            var corpo = await CorpoAsync(resposta);
            Assert.Equal(uteis, TextoOuNulo(corpo, "descricao")!.Length);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        }
    }
}
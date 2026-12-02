using System.Net;
using System.Text.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "ConteudoHostil")]
public class HtmlHostilTests : InjecaoBase
{
    public static IEnumerable<object[]> NomeEmTodosOsAlvos() => ParaTodosOsAlvos(Payloads.Html);
    public static IEnumerable<object[]> DescricaoEmCartao() => ParaCartao(Payloads.Html);
    public static IEnumerable<object[]> NomeComMarcacaoEmTodosOsAlvos() => ParaTodosOsAlvos(Payloads.HtmlComMarcacao);
    public static IEnumerable<object[]> NomeEmCriar() => ParaCriar(Payloads.Html);

    [Theory(DisplayName = "HTML e script no nome: gravado e devolvido sem alteração, em resposta JSON")]
    [MemberData(nameof(NomeEmTodosOsAlvos))]
    public async Task Nome_EGravadoSemAlteracao(string recurso, string operacao, string payload)
    {
        var cenario = await PrepararAsync();

        var resposta = await EnviarAsync(cenario, recurso, operacao, Corpo(payload, 1));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(payload, corpo.GetProperty("nome").GetString());
        Assert.Contains(payload, await NomesGravadosAsync(cenario, recurso));
    }

    [Theory(DisplayName = "HTML e script na descrição: gravado e devolvido sem alteração")]
    [MemberData(nameof(DescricaoEmCartao))]
    public async Task Descricao_EGravadaSemAlteracao(string operacao, string payload)
    {
        var cenario = await PrepararAsync();

        var resposta = await EnviarAsync(cenario, "cartao", operacao, CorpoComDescricao(payload));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(payload, TextoOuNulo(corpo, "descricao"));
        Assert.Contains(payload, await DescricoesGravadasAsync(cenario));
    }

    // Defesa em profundidade: o JSON bruto escapa a marcação; após parse, o valor permanece intacto.
    [Theory(DisplayName = "JSON bruto de sucesso escapa marcação e preserva o valor após parse")]
    [MemberData(nameof(NomeComMarcacaoEmTodosOsAlvos))]
    public async Task CorpoBruto_NaoTemMarcacaoCrua(string recurso, string operacao, string payload)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(payload, 1));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<", texto);
        Assert.DoesNotContain(">", texto);
        // e, lido como JSON, o valor continua idêntico ao enviado
        Assert.Equal(payload, JsonDocument.Parse(texto).RootElement.GetProperty("nome").GetString());
    }

    [Theory(DisplayName = "Erro 409 com nome hostil: resposta JSON não ecoa a entrada")]
    [MemberData(nameof(NomeEmCriar))]
    public async Task Erro409_NaoEcoaPayload_EPermaneceJson(string recurso, string payload)
    {
        var cenario = await PrepararAsync();
        await EnviarAsync(cenario, recurso, "criar", Corpo(payload, 1));

        var segunda = await EnviarAsync(cenario, recurso, "criar", Corpo(payload, 1));

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);

        // A resposta de erro é JSON e não deve refletir conteúdo controlado pelo usuário.
        var tipo = segunda.Content.Headers.ContentType?.MediaType;
        Assert.NotNull(tipo);
        Assert.Contains("json", tipo);

        var texto = await segunda.Content.ReadAsStringAsync();
        var detalhe = JsonDocument.Parse(texto).RootElement.GetProperty("detail").GetString();
        Assert.Equal("Já existe um recurso com os dados informados.", detalhe);
        Assert.DoesNotContain(payload, detalhe);
        Assert.DoesNotContain(payload, texto);
    }
}
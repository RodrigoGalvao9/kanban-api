using System.Net;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Injecao")]
public class SqlInjecaoTests : InjecaoBase
{
    public static IEnumerable<object[]> NomeEmTodosOsAlvos() => ParaTodosOsAlvos(Payloads.Sql);
    public static IEnumerable<object[]> DescricaoEmCartao() => ParaCartao(Payloads.Sql);
    public static IEnumerable<object[]> NomeEmCriar() => ParaCriar(Payloads.Sql);

    [Theory(DisplayName = "SQL injection no nome: o texto é gravado literalmente e as tabelas continuam intactas")]
    [MemberData(nameof(NomeEmTodosOsAlvos))]
    public async Task Nome_EGravadoLiteralmenteEOBancoFicaIntacto(
        string recurso, string operacao, string payload)
    {
        var cenario = await PrepararAsync();

        var resposta = await EnviarAsync(cenario, recurso, operacao, Corpo(payload, 1));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        Assert.Contains(payload, await NomesGravadosAsync(cenario, recurso));
        Assert.Equal(ContagemEsperada(recurso, operacao), await ContagensAsync());
    }

    [Theory(DisplayName = "SQL injection na descrição: o texto é gravado literalmente e as tabelas continuam intactas")]
    [MemberData(nameof(DescricaoEmCartao))]
    public async Task Descricao_EGravadaLiteralmenteEOBancoFicaIntacto(string operacao, string payload)
    {
        var cenario = await PrepararAsync();

        var resposta = await EnviarAsync(cenario, "cartao", operacao, CorpoComDescricao(payload));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        Assert.Contains(payload, await DescricoesGravadasAsync(cenario));
        Assert.Equal(ContagemEsperada("cartao", operacao), await ContagensAsync());
    }

    [Theory(DisplayName = "SQL injection de segunda ordem: nome malicioso já gravado, ao ser repetido, devolve 409 e não 500")]
    [MemberData(nameof(NomeEmCriar))]
    public async Task NomeJaGravado_AoSerRepetido_Devolve409(string recurso, string payload)
    {
        var cenario = await PrepararAsync();
        var primeira = await EnviarAsync(cenario, recurso, "criar", Corpo(payload, 1));
        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);

        // A segunda criação consulta o banco comparando com o nome malicioso já gravado
        var segunda = await EnviarAsync(cenario, recurso, "criar", Corpo(payload, 1));

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
    }
}
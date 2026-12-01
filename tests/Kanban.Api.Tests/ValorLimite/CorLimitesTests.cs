#pragma warning disable xUnit1026

using System.Net;
using Kanban.Api.Tests.Particionamento;
using Xunit;

namespace Kanban.Api.Tests.ValorLimite;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "ValorLimite")]
public class CorLimitesTests : ParticionamentoBase
{
    public static IEnumerable<object[]> CoresExtremas() => PorRecursoEOperacao(
        Caso("maior int (2147483647)", int.MaxValue),
        Caso("um acima do maior int (estouro)", 2147483648L),
        Caso("menor int (-2147483648)", int.MinValue),
        Caso("decimal dentro da faixa (1.5)", 1.5));

    [Theory(DisplayName = "Cor com valor extremo ou decimal devolve 400")]
    [MemberData(nameof(CoresExtremas))]
    public async Task CorExtrema_Retorna400(string recurso, string operacao, string borda, object cor)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo("Valido", cor));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
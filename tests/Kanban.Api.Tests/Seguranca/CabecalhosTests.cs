using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Cabecalhos")]
public class CabecalhosDeSegurancaTests : RespostasBase
{
    [Theory(DisplayName = "Toda resposta da API (sucesso ou erro) traz X-Content-Type-Options: nosniff")]
    [MemberData(nameof(Cenarios))]
    public async Task Resposta_TemNosniff(string cenario, int statusEsperado)
    {
        var resposta = await ProvocarAsync(cenario, origem: null);

        Assert.Equal(statusEsperado, (int)resposta.StatusCode);
        Assert.Equal("nosniff", Cabecalho(resposta, "X-Content-Type-Options"));
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Cabecalhos")]
public class ErroInesperadoCabecalhosTests : RespostasBase
{
    public ErroInesperadoCabecalhosTests() : base("Production", compartilharFabrica: false) { }

    private Task QuebrarOBancoAsync() =>
        AlterarBancoAsync(db => db.Database.ExecuteSqlRawAsync("""DROP TABLE "Quadros" CASCADE;"""));

    [Fact(DisplayName = "Erro 500 de origem permitida mantém o cabeçalho CORS (senão o navegador esconde o erro)")]
    public async Task Erro500_MantemCors()
    {
        await QuebrarOBancoAsync();

        var resposta = await EnviarAsync(HttpMethod.Get, "/api/v1/quadros", OrigemPermitida);

        Assert.Equal(500, (int)resposta.StatusCode);
        Assert.Equal(OrigemPermitida, Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }

    [Fact(DisplayName = "Erro 500 também traz X-Content-Type-Options: nosniff")]
    public async Task Erro500_TemNosniff()
    {
        await QuebrarOBancoAsync();

        var resposta = await EnviarAsync(HttpMethod.Get, "/api/v1/quadros", origem: null);

        Assert.Equal(500, (int)resposta.StatusCode);
        Assert.Equal("nosniff", Cabecalho(resposta, "X-Content-Type-Options"));
    }
}
using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Infraestrutura;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
[Trait("Categoria", "Seguranca")]
public class ErroInesperadoTests : ApiTestBase
{
    // O que importa para segurança é o comportamento em produção
    public ErroInesperadoTests() : base("Production", compartilharFabrica: false) { }

    // Apaga uma tabela do banco de teste: qualquer consulta a ela passa a falhar
    // com um erro que a API não previu (nem é NaoEncontrado, nem Conflito).
    private Task QuebrarOBancoAsync() =>
        AlterarBancoAsync(db => db.Database.ExecuteSqlRawAsync("""DROP TABLE "Quadros" CASCADE;"""));

    [Fact(DisplayName = "Erro inesperado: devolve 500, sem se disfarçar de 404 ou 409")]
    public async Task ErroInesperado_Retorna500()
    {
        await QuebrarOBancoAsync();

        var resposta = await Client.GetAsync("/api/v1/quadros");

        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
    }

    [Fact(DisplayName = "Erro inesperado: o corpo não vaza detalhes internos")]
    public async Task ErroInesperado_NaoVazaDetalhesInternos()
    {
        await QuebrarOBancoAsync();

        var resposta = await Client.GetAsync("/api/v1/quadros");
        var corpo = await resposta.Content.ReadAsStringAsync();

        Assert.DoesNotContain("NpgsqlException", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PostgresException", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("does not exist", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Quadros", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Kanban.Api.", corpo, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Erro inesperado: a resposta segue o formato padrão de erro com status 500")]
    public async Task ErroInesperado_SegueOFormatoPadraoDeErro()
    {
        await QuebrarOBancoAsync();

        var resposta = await Client.GetAsync("/api/v1/quadros");

        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.NotNull(erro);
        Assert.Equal(500, erro.Status);
    }
}
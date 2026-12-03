using System.Net;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "ExposicaoDeInformacao")]
public class DocumentacaoEmProducaoTests : ApiTestBase
{
    public DocumentacaoEmProducaoTests() : base("Production") { }

    [Theory(DisplayName = "Produção: a documentação da API (Swagger e OpenAPI) não é exposta")]
    [InlineData("/swagger/index.html")]
    [InlineData("/openapi/v1.json")]
    public async Task EmProducao_Retorna404(string rota)
    {
        var resposta = await Client.GetAsync(rota);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "ExposicaoDeInformacao")]
public class DocumentacaoEmDesenvolvimentoTests : ApiTestBase
{
    [Theory(DisplayName = "Desenvolvimento: a documentação da API fica disponível")]
    [InlineData("/swagger/index.html")]
    [InlineData("/openapi/v1.json")]
    public async Task EmDesenvolvimento_Retorna200(string rota)
    {
        var resposta = await Client.GetAsync(rota);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
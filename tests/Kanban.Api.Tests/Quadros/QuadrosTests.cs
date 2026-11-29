using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Quadros;

public class QuadrosTests : IDisposable
{
    private readonly KanbanApiFactory _factory = new();
    private readonly HttpClient _client;

    public QuadrosTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Listar_SemQuadros_Retorna200ComListaVazia()
    {
        // Act
        var resposta = await _client.GetAsync("/api/v1/quadros");

        // Assert
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var quadros = await resposta.Content.ReadFromJsonAsync<List<QuadroResposta>>();
        Assert.NotNull(quadros);
        Assert.Empty(quadros);
    }

    [Fact]
    public async Task Criar_ComDadosValidos_Retorna201EOQuadroPodeSerAberto()
    {
        // Arrange
        var corpo = new { nome = "Trabalho", cor = 1 };

        // Act
        var resposta = await _client.PostAsJsonAsync("/api/v1/quadros", corpo);

        // Assert: resposta da criação
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<QuadroResposta>();
        Assert.NotNull(criado);
        Assert.True(criado.Id > 0);
        Assert.Equal("Trabalho", criado.Nome);
        Assert.Equal(1, criado.Cor);

        // Assert: o quadro realmente foi gravado e pode ser aberto
        var abrir = await _client.GetAsync($"/api/v1/quadros/{criado.Id}");
        Assert.Equal(HttpStatusCode.OK, abrir.StatusCode);
    }
}
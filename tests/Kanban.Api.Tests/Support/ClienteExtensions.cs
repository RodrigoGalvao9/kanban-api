using System.Net.Http.Json;

namespace Kanban.Api.Tests.Support;

public static class ClienteExtensions
{
    // Prepara um quadro para o teste. Se a preparação falhar, o teste quebra aqui,
    // com um erro claro, em vez de falhar mais adiante por um motivo confuso.
    public static async Task<QuadroResposta> CriarQuadroAsync(
        this HttpClient client, string nome, int cor = 1)
    {
        var resposta = await client.PostAsJsonAsync("/api/v1/quadros", new { nome, cor });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<QuadroResposta>())!;
    }
}
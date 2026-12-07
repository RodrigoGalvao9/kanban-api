using System.Net.Http.Json;

namespace Kanban.Api.Tests.Support;

public static class ClienteExtensions
{
    // Estes métodos preparam dados para o teste. Se a preparação falhar,
    // o teste quebra aqui, com erro claro, em vez de falhar adiante por motivo confuso.

    public static async Task<QuadroResposta> CriarQuadroAsync(
        this HttpClient client, string nome, int cor = 1)
    {
        var resposta = await client.PostAsJsonAsync("/api/v1/quadros", new { nome, cor });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<QuadroResposta>())!;
    }

    public static async Task<ColunaDetalheResposta> CriarColunaAsync(
        this HttpClient client, int quadroId, string nome, int cor = 1)
    {
        var resposta = await client.PostAsJsonAsync($"/api/v1/quadros/{quadroId}/colunas", new { nome, cor });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>())!;
    }

    public static async Task<CartaoDetalheResposta> CriarCartaoAsync(
        this HttpClient client, int colunaId, string nome, int cor = 1, string? descricao = null)
    {
        var resposta = await client.PostAsJsonAsync(
            $"/api/v1/colunas/{colunaId}/cartoes", new { nome, cor, descricao });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>())!;
    }

    public static async Task<QuadroCompletoResposta> AbrirQuadroAsync(
        this HttpClient client, int quadroId)
    {
        var resposta = await client.GetAsync($"/api/v1/quadros/{quadroId}");
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<QuadroCompletoResposta>())!;
    }

    public static async Task<UsuarioResposta> RegistrarUsuarioAsync(
        this HttpClient client, string email, string senha)
    {
        var resposta = await client.PostAsJsonAsync("/api/v1/auth/registrar", new { email, senha });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<UsuarioResposta>())!;
    }

    public static async Task<TokenResposta> EntrarAsync(
        this HttpClient client, string email, string senha)
    {
        var resposta = await client.PostAsJsonAsync("/api/v1/auth/entrar", new { email, senha });
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<TokenResposta>())!;
    }

    public static Task<HttpResponseMessage> PatchJsonAsync<T>(this HttpClient client, string url, T corpo)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = JsonContent.Create(corpo)
        };
        return client.SendAsync(requisicao);
    }
}
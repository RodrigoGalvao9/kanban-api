using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class ProtecaoDasRotasTests : ApiTestBase
{
    // As únicas rotas que não exigem login: não dá para exigir token de quem ainda não tem conta.
    private static readonly string[] RotasPublicas =
    {
        "POST /api/v1/auth/registrar",
        "POST /api/v1/auth/entrar"
    };

    private static readonly string[] Metodos = { "get", "put", "post", "delete", "patch" };

    // Lê as operações do próprio documento OpenAPI: uma rota nova entra na verificação sem alterar este teste
    private async Task<List<(HttpMethod Metodo, string Rota, string Nome)>> OperacoesAsync()
    {
        using var documento = JsonDocument.Parse(await Client.GetStringAsync("/openapi/v1.json"));
        var operacoes = new List<(HttpMethod, string, string)>();

        foreach (var caminho in documento.RootElement.GetProperty("paths").EnumerateObject())
        {
            var rota = Regex.Replace(caminho.Name, @"\{[^}]+\}", "1");
            foreach (var operacao in caminho.Value.EnumerateObject().Where(o => Metodos.Contains(o.Name)))
            {
                var metodo = new HttpMethod(operacao.Name.ToUpperInvariant());
                operacoes.Add((metodo, rota, $"{metodo.Method} {caminho.Name}"));
            }
        }

        // Protege o teste de passar à toa se a leitura do documento devolver pouca coisa
        Assert.True(operacoes.Count >= 16, $"Esperava ao menos 16 operações no OpenAPI, li {operacoes.Count}.");
        return operacoes;
    }

    private static HttpRequestMessage Requisicao(HttpMethod metodo, string rota, string? authorization)
    {
        var requisicao = new HttpRequestMessage(metodo, rota);
        if (metodo == HttpMethod.Post || metodo == HttpMethod.Put || metodo.Method == "PATCH")
            requisicao.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        if (authorization is not null)
            requisicao.Headers.TryAddWithoutValidation("Authorization", authorization);

        return requisicao;
    }

    private async Task<List<string>> RotasProtegidasQueNaoDeram401Async(HttpClient cliente, string? authorization)
    {
        var falhas = new List<string>();
        foreach (var (metodo, rota, nome) in await OperacoesAsync())
        {
            if (RotasPublicas.Contains(nome))
                continue;

            var resposta = await cliente.SendAsync(Requisicao(metodo, rota, authorization));
            if (resposta.StatusCode != HttpStatusCode.Unauthorized)
                falhas.Add($"{nome}: esperava 401, veio {(int)resposta.StatusCode}");
        }

        return falhas;
    }

    [Fact(DisplayName = "Sem token, toda rota fora o registro e o login responde 401")]
    public async Task SemToken_TodasAsRotasProtegidasDao401()
    {
        var falhas = await RotasProtegidasQueNaoDeram401Async(CriarClienteAnonimo(), authorization: null);

        Assert.Empty(falhas);
    }

    [Fact(DisplayName = "Com um token inválido, toda rota fora o registro e o login responde 401")]
    public async Task ComTokenInvalido_TodasAsRotasProtegidasDao401()
    {
        var falhas = await RotasProtegidasQueNaoDeram401Async(CriarClienteAnonimo(), "Bearer isto.nao.e.um.jwt");

        Assert.Empty(falhas);
    }

    [Fact(DisplayName = "O registro e o login continuam acessíveis sem token")]
    public async Task RegistroELogin_NaoExigemToken()
    {
        var anonimo = CriarClienteAnonimo();

        var registrar = await anonimo.PostAsJsonAsync("/api/v1/auth/registrar", new { });
        var entrar = await anonimo.PostAsJsonAsync("/api/v1/auth/entrar", new { });

        // 400 (dados faltando) e não 401: a rota respondeu, em vez de barrar por falta de login
        Assert.Equal(HttpStatusCode.BadRequest, registrar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, entrar.StatusCode);
    }

    [Fact(DisplayName = "Com um token válido, nenhuma rota responde 401")]
    public async Task ComTokenValido_NenhumaRotaDa401()
    {
        var falhas = new List<string>();
        foreach (var (metodo, rota, nome) in await OperacoesAsync())
        {
            var resposta = await Client.SendAsync(Requisicao(metodo, rota, authorization: null));
            if (resposta.StatusCode == HttpStatusCode.Unauthorized)
                falhas.Add($"{nome}: veio 401 com token válido");
        }

        Assert.Empty(falhas);
    }

    [Fact(DisplayName = "O quadro criado pertence ao usuário do token")]
    public async Task CriarQuadro_ODonoEOUsuarioDoToken()
    {
        await Client.CriarQuadroAsync("Trabalho");

        var donoId = await LerBancoAsync(db => db.Quadros.Select(q => q.UsuarioId).SingleAsync());

        Assert.Equal(UsuarioLogado.Id, donoId);
    }

    [Fact(DisplayName = "Token de uma conta apagada não cria quadro: 401")]
    public async Task CriarQuadro_ComTokenDeContaApagada_Retorna401()
    {
        await AlterarBancoAsync(async db =>
            await db.Usuarios.Where(u => u.Id == UsuarioLogado.Id).ExecuteDeleteAsync());

        var resposta = await Client.PostAsJsonAsync("/api/v1/quadros", new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal(0, await LerBancoAsync(db => db.Quadros.CountAsync()));
    }
}

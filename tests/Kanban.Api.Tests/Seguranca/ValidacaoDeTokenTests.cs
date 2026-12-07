using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class ValidacaoDeTokenTests : ApiTestBase
{
    private const string Eu = "/api/v1/auth/eu";
    private const string Senha = "uma-senha-valida-123";

    private async Task<HttpResponseMessage> ChamarAsync(string? authorization, string rota = Eu)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Get, rota);
        if (authorization is not null)
            requisicao.Headers.TryAddWithoutValidation("Authorization", authorization);

        return await Client.SendAsync(requisicao);
    }

    [Fact(DisplayName = "Sem token: 401 com o desafio Bearer e uma mensagem genérica")]
    public async Task SemToken_Retorna401()
    {
        var resposta = await ChamarAsync(null);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal("Bearer", resposta.Headers.WwwAuthenticate.ToString());
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.Equal("Não autenticado", erro!.Title);
        Assert.Equal("Credenciais ausentes ou inválidas.", erro.Detail);
    }

    [Fact(DisplayName = "Com o token do login: 200 e os dados do próprio usuário")]
    public async Task TokenDoLogin_Retorna200ComOUsuario()
    {
        var usuario = await Client.RegistrarUsuarioAsync("ana@exemplo.com", Senha);
        var token = await Client.EntrarAsync("ana@exemplo.com", Senha);

        var resposta = await ChamarAsync($"Bearer {token.AccessToken}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(usuario, await resposta.Content.ReadFromJsonAsync<UsuarioResposta>());
    }

    [Fact(DisplayName = "Tokens forjados, estragados ou fora do prazo são todos recusados com a mesma resposta 401")]
    public async Task TokensInvalidos_SaoRecusados()
    {
        var ana = await Client.RegistrarUsuarioAsync("ana@exemplo.com", Senha);
        var bia = await Client.RegistrarUsuarioAsync("bia@exemplo.com", Senha);
        var agora = DateTime.UtcNow;
        var tokenDaAna = JwtDeTeste.Gerar(ana.Id);

        var tokenExpirado = JwtDeTeste.Gerar(ana.Id, ajustar: d =>
        {
            d.IssuedAt = agora.AddHours(-2);
            d.NotBefore = agora.AddHours(-2);
            d.Expires = agora.AddHours(-1);
        });
        var tokenAindaNaoValido = JwtDeTeste.Gerar(ana.Id, ajustar: d =>
        {
            d.NotBefore = agora.AddHours(1);
            d.Expires = agora.AddHours(2);
        });
        var tokenSemSub = JwtDeTeste.Gerar(ana.Id, ajustar: d =>
            d.Subject = new ClaimsIdentity(new[] { new Claim("email", "ana@exemplo.com") }));
        var tokenComSubTexto = JwtDeTeste.Gerar(ana.Id, ajustar: d =>
            d.Subject = new ClaimsIdentity(new[] { new Claim("sub", "abc") }));

        // O primeiro caso é o controle: prova que o gerador de tokens de teste produz um token que a API aceita.
        // Sem ele, todos os outros poderiam estar sendo recusados por um defeito do próprio teste.
        var casos = new (string Nome, string Cabecalho, HttpStatusCode Esperado)[]
        {
            ("controle: token válido gerado pelo teste", $"Bearer {tokenDaAna}", HttpStatusCode.OK),
            ("assinado com outra chave", $"Bearer {JwtDeTeste.Gerar(ana.Id, chave: "outra-chave-bem-longa-0123456789-abcdef")}", HttpStatusCode.Unauthorized),
            ("assinatura adulterada", $"Bearer {JwtDeTeste.ComAssinaturaAdulterada(tokenDaAna)}", HttpStatusCode.Unauthorized),
            ("corpo trocado para outro usuário, com a assinatura antiga", $"Bearer {JwtDeTeste.ComSubTrocado(tokenDaAna, bia.Id)}", HttpStatusCode.Unauthorized),
            ("sem assinatura (alg none)", $"Bearer {JwtDeTeste.SemAssinatura(ana.Id)}", HttpStatusCode.Unauthorized),
            ("algoritmo HS512 em vez de HS256", $"Bearer {JwtDeTeste.Gerar(ana.Id, algoritmo: SecurityAlgorithms.HmacSha512)}", HttpStatusCode.Unauthorized),
            ("expirado", $"Bearer {tokenExpirado}", HttpStatusCode.Unauthorized),
            ("ainda não válido", $"Bearer {tokenAindaNaoValido}", HttpStatusCode.Unauthorized),
            ("emissor errado", $"Bearer {JwtDeTeste.Gerar(ana.Id, ajustar: d => d.Issuer = "outro-emissor")}", HttpStatusCode.Unauthorized),
            ("destinatário errado", $"Bearer {JwtDeTeste.Gerar(ana.Id, ajustar: d => d.Audience = "outro-destinatario")}", HttpStatusCode.Unauthorized),
            ("sem o claim sub", $"Bearer {tokenSemSub}", HttpStatusCode.Unauthorized),
            ("sub que não é número", $"Bearer {tokenComSubTexto}", HttpStatusCode.Unauthorized),
            ("token válido, mas esquema Basic", $"Basic {tokenDaAna}", HttpStatusCode.Unauthorized),
            ("token válido, mas sem o esquema", tokenDaAna, HttpStatusCode.Unauthorized),
            ("Bearer vazio", "Bearer ", HttpStatusCode.Unauthorized),
            ("texto que não é JWT", "Bearer isto.nao.e.um.jwt", HttpStatusCode.Unauthorized),
        };

        var falhas = new List<string>();
        foreach (var (nome, cabecalho, esperado) in casos)
        {
            var resposta = await ChamarAsync(cabecalho);
            var corpo = await resposta.Content.ReadAsStringAsync();

            if (resposta.StatusCode != esperado)
                falhas.Add($"{nome}: esperava {(int)esperado}, veio {(int)resposta.StatusCode}");

            if (esperado != HttpStatusCode.Unauthorized)
                continue;

            // O motivo da recusa não pode vazar nem no corpo nem no cabeçalho
            if (resposta.Headers.WwwAuthenticate.ToString() != "Bearer")
                falhas.Add($"{nome}: WWW-Authenticate vazou detalhes: {resposta.Headers.WwwAuthenticate}");

            foreach (var pista in new[] { "expired", "signature", "IDX", "audience", "issuer", "lifetime", "algorithm" })
                if (corpo.Contains(pista, StringComparison.OrdinalIgnoreCase))
                    falhas.Add($"{nome}: o corpo da resposta vazou \"{pista}\"");
        }

        Assert.Empty(falhas);
    }

    [Fact(DisplayName = "Token de um usuário que foi apagado: 401")]
    public async Task TokenDeUsuarioApagado_Retorna401()
    {
        var ana = await Client.RegistrarUsuarioAsync("ana@exemplo.com", Senha);
        var token = await Client.EntrarAsync("ana@exemplo.com", Senha);
        await AlterarBancoAsync(async db =>
            await db.Usuarios.Where(u => u.Id == ana.Id).ExecuteDeleteAsync());

        var resposta = await ChamarAsync($"Bearer {token.AccessToken}");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact(DisplayName = "O token na query string não é aceito")]
    public async Task TokenNaQueryString_Retorna401()
    {
        var ana = await Client.RegistrarUsuarioAsync("ana@exemplo.com", Senha);
        var token = JwtDeTeste.Gerar(ana.Id);

        var resposta = await ChamarAsync(null, $"{Eu}?access_token={token}");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}

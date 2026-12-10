using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class AutenticacaoTests : ApiTestBase
{
    public AutenticacaoTests() : base(autenticar: false) { }

    private const string Registrar = "/api/v1/auth/registrar";
    private const string Entrar = "/api/v1/auth/entrar";
    private const string Email = "ana@exemplo.com";
    private const string Senha = "uma-senha-valida-123";

    [Fact(DisplayName = "Registrar: dados válidos devolvem 201 com id e e-mail, sem senha nem hash")]
    public async Task Registrar_DadosValidos_Retorna201()
    {
        var resposta = await Client.PostAsJsonAsync(Registrar, new { email = Email, senha = Senha });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.Contains(Email, corpo);
        Assert.DoesNotContain(Senha, corpo);
        Assert.DoesNotContain("hash", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha", corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "Registrar: o e-mail é guardado em minúsculas e a senha vira hash que confere")]
    public async Task Registrar_NormalizaEmail_EGuardaSoOHash()
    {
        await Client.RegistrarUsuarioAsync("ANA@Exemplo.COM", Senha);

        var usuario = await LerBancoAsync(db => db.Usuarios.AsNoTracking().SingleAsync());

        Assert.Equal(Email, usuario.Email);
        Assert.NotEqual(Senha, usuario.SenhaHash);
        Assert.DoesNotContain(Senha, usuario.SenhaHash);
        var conferencia = new PasswordHasher<Usuario>().VerifyHashedPassword(usuario, usuario.SenhaHash, Senha);
        Assert.Equal(PasswordVerificationResult.Success, conferencia);
    }

    [Fact(DisplayName = "Registrar: e-mail repetido (mesmo em outra caixa) devolve 409 sem repetir o e-mail")]
    public async Task Registrar_EmailRepetido_Retorna409()
    {
        await Client.RegistrarUsuarioAsync(Email, Senha);

        var resposta = await Client.PostAsJsonAsync(Registrar, new { email = "ANA@Exemplo.com", senha = Senha });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Email, corpo, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await LerBancoAsync(db => db.Usuarios.CountAsync()));
    }

    [Theory(DisplayName = "Registrar: dados inválidos devolvem 400 e nada é gravado")]
    [InlineData("", "uma-senha-valida-123")]
    [InlineData("sem-arroba", "uma-senha-valida-123")]
    [InlineData("ana@exemplo.com", "")]
    [InlineData("ana@exemplo.com", "curta")]
    [InlineData("ana@exemplo.com", "123456789")]
    public async Task Registrar_DadosInvalidos_Retorna400(string email, string senha)
    {
        var resposta = await Client.PostAsJsonAsync(Registrar, new { email, senha });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await LerBancoAsync(db => db.Usuarios.CountAsync()));
    }

    [Fact(DisplayName = "Registrar: senha com mais de 128 caracteres devolve 400")]
    public async Task Registrar_SenhaGigante_Retorna400()
    {
        var resposta = await Client.PostAsJsonAsync(
            Registrar, new { email = Email, senha = new string('a', 129) });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Registrar: corpo sem campos devolve 400")]
    public async Task Registrar_CorpoVazio_Retorna400()
    {
        var resposta = await Client.PostAsJsonAsync(Registrar, new { });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact(DisplayName = "Registrar: caractere nulo no e-mail ou na senha devolve 400")]
    public async Task Registrar_CaractereNulo_Retorna400()
    {
        var comNuloNoEmail = await Client.PostAsJsonAsync(Registrar, new { email = "a\0b@exemplo.com", senha = Senha });
        var comNuloNaSenha = await Client.PostAsJsonAsync(Registrar, new { email = Email, senha = "senha\0com-nulo-123" });

        Assert.Equal(HttpStatusCode.BadRequest, comNuloNoEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, comNuloNaSenha.StatusCode);
    }

    [Fact(DisplayName = "Entrar: credenciais certas devolvem um token assinado, do usuário, com validade")]
    public async Task Entrar_CredenciaisCertas_DevolveTokenValido()
    {
        var usuario = await Client.RegistrarUsuarioAsync(Email, Senha);

        var token = await Client.EntrarAsync(Email, Senha);

        Assert.Equal("Bearer", token.TipoDoToken);
        Assert.True(token.ExpiraEm > DateTime.UtcNow);
        var resultado = await new JsonWebTokenHandler().ValidateTokenAsync(token.AccessToken, JwtDeTeste.Parametros());
        Assert.True(resultado.IsValid, resultado.Exception?.Message);
        var jwt = Assert.IsType<JsonWebToken>(resultado.SecurityToken);
        Assert.Equal(usuario.Id.ToString(), jwt.Subject);
        Assert.Equal(Email, jwt.GetPayloadValue<string>("email"));
    }

    [Fact(DisplayName = "Entrar: o e-mail vale em qualquer caixa")]
    public async Task Entrar_EmailEmOutraCaixa_Funciona()
    {
        await Client.RegistrarUsuarioAsync(Email, Senha);

        var token = await Client.EntrarAsync("  ANA@Exemplo.com ", Senha);

        Assert.False(string.IsNullOrEmpty(token.AccessToken));
    }

    [Fact(DisplayName = "Entrar: o token nunca carrega senha nem hash")]
    public async Task Entrar_TokenNaoCarregaSegredos()
    {
        await Client.RegistrarUsuarioAsync(Email, Senha);

        var token = await Client.EntrarAsync(Email, Senha);

        var tipos = new JsonWebToken(token.AccessToken).Claims.Select(c => c.Type.ToLowerInvariant()).ToArray();
        Assert.DoesNotContain(tipos, t => t.Contains("senha") || t.Contains("hash") || t.Contains("password"));
        Assert.DoesNotContain(Senha, token.AccessToken);
    }

    [Fact(DisplayName = "Entrar: senha errada e e-mail inexistente dão a mesma resposta 401, com o desafio Bearer")]
    public async Task Entrar_SenhaErradaOuEmailInexistente_RespostaIdentica()
    {
        await Client.RegistrarUsuarioAsync(Email, Senha);

        var senhaErrada = await Client.PostAsJsonAsync(Entrar, new { email = Email, senha = "outra-senha-errada-1" });
        var emailInexistente = await Client.PostAsJsonAsync(Entrar, new { email = "nao@existe.com", senha = "outra-senha-errada-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, senhaErrada.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, emailInexistente.StatusCode);
        Assert.Equal(
            await senhaErrada.Content.ReadAsStringAsync(),
            await emailInexistente.Content.ReadAsStringAsync());
        Assert.Contains("Bearer", senhaErrada.Headers.WwwAuthenticate.ToString());
    }

    [Theory(DisplayName = "Entrar: hash inválido guardado no banco vale como senha errada, não como erro 500")]
    [InlineData("AA==")]
    [InlineData("isto-nao-e-base64!!")]
    [InlineData("")]
    public async Task Entrar_HashInvalidoNoBanco_Retorna401(string hash)
    {
        await AlterarBancoAsync(async db =>
        {
            db.Usuarios.Add(new Usuario { Email = "legado@kanban.local", SenhaHash = hash });
            await db.SaveChangesAsync();
        });

        var resposta = await Client.PostAsJsonAsync(Entrar, new { email = "legado@kanban.local", senha = Senha });

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact(DisplayName = "Entrar: campos ausentes devolvem 400")]
    public async Task Entrar_CamposAusentes_Retorna400()
    {
        var resposta = await Client.PostAsJsonAsync(Entrar, new { });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}

using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Kanban.Api.Tests.Support;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Service")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class AuthServiceTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static AuthService CriarService(KanbanDbContext db, bool cadastroHabilitado = true)
    {
        var jwt = Options.Create(new JwtOptions
        {
            Key = JwtDeTeste.Chave,
            Issuer = JwtDeTeste.Issuer,
            Audience = JwtDeTeste.Audience,
            MinutosDeValidade = 60
        });

        return new AuthService(
            db,
            new PasswordHasher<Usuario>(),
            new TokenService(jwt, new RelogioFixo(Inicio)),
            Options.Create(new RegistroOptions { Habilitado = cadastroHabilitado }));
    }

    private static RegistrarUsuarioDto NovoCadastro(string email = "ana@exemplo.com") =>
        new() { Email = email, Senha = "uma-senha-valida-123" };

    [Fact(DisplayName = "Com o cadastro desabilitado, registrar é recusado e nada é gravado")]
    public async Task CadastroDesabilitado_RecusaERegistroNaoGrava()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();
        var service = CriarService(db, cadastroHabilitado: false);

        await Assert.ThrowsAsync<CadastroDesabilitadoException>(() => service.RegistrarAsync(NovoCadastro()));

        Assert.Equal(0, await db.Usuarios.CountAsync());
    }

    [Fact(DisplayName = "Com o cadastro desabilitado, quem já tem conta continua entrando")]
    public async Task CadastroDesabilitado_NaoImpedeLogin()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();
        await CriarService(db).RegistrarAsync(NovoCadastro());

        var token = await CriarService(db, cadastroHabilitado: false)
            .EntrarAsync(new EntrarDto { Email = "ana@exemplo.com", Senha = "uma-senha-valida-123" });

        Assert.False(string.IsNullOrEmpty(token.AccessToken));
    }

    [Fact(DisplayName = "O token vale pelo tempo configurado, contado a partir do relógio")]
    public async Task Token_ValePeloTempoConfigurado()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();
        var service = CriarService(db);
        await service.RegistrarAsync(NovoCadastro());

        var token = await service.EntrarAsync(
            new EntrarDto { Email = "ana@exemplo.com", Senha = "uma-senha-valida-123" });

        var esperado = Inicio.UtcDateTime.AddMinutes(60);
        var jwt = new JsonWebToken(token.AccessToken);
        Assert.Equal(esperado, token.ExpiraEm);
        Assert.Equal(esperado, jwt.ValidTo);
        Assert.Equal(Inicio.UtcDateTime, jwt.ValidFrom);
    }

    [Fact(DisplayName = "Obter usuário devolve só o id e o e-mail")]
    public async Task ObterUsuario_DevolveIdEEmail()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();
        var service = CriarService(db);
        var criado = await service.RegistrarAsync(NovoCadastro());

        var usuario = await service.ObterUsuarioAsync(criado.Id);

        Assert.Equal(new UsuarioDto(criado.Id, "ana@exemplo.com"), usuario);
    }

    [Fact(DisplayName = "Obter usuário que não existe é sessão inválida")]
    public async Task ObterUsuario_Inexistente_EhSessaoInvalida()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();

        await Assert.ThrowsAsync<SessaoInvalidaException>(() => CriarService(db).ObterUsuarioAsync(12345));
    }

    [Fact(DisplayName = "Dois logins geram tokens diferentes (identificador único por token)")]
    public async Task Token_TemIdentificadorUnico()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();
        var service = CriarService(db);
        await service.RegistrarAsync(NovoCadastro());
        var dados = new EntrarDto { Email = "ana@exemplo.com", Senha = "uma-senha-valida-123" };

        var primeiro = await service.EntrarAsync(dados);
        var segundo = await service.EntrarAsync(dados);

        Assert.NotEqual(primeiro.AccessToken, segundo.AccessToken);
        Assert.NotEqual(new JsonWebToken(primeiro.AccessToken).Id, new JsonWebToken(segundo.AccessToken).Id);
    }
}

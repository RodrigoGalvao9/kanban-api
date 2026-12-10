using System.Security.Claims;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Kanban.Api.Tests.Infraestrutura;

[Trait("Camada", "Unidade")]
[Trait("Tecnica", "CaixaBranca")]
public class UsuarioAtualTests
{
    private static UsuarioAtual Criar(string? sub, bool comContextoHttp = true)
    {
        var claims = sub is null ? Array.Empty<Claim>() : new[] { new Claim("sub", sub) };
        var contexto = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "teste")) };

        return new UsuarioAtual(new HttpContextAccessor { HttpContext = comContextoHttp ? contexto : null });
    }

    [Fact(DisplayName = "O usuário atual é o do claim sub do token")]
    public void Id_EhOSubDoToken()
    {
        Assert.Equal(7, Criar("7").Id);
    }

    [Fact(DisplayName = "Sem contexto HTTP não há usuário: sessão inválida")]
    public void SemContextoHttp_EhSessaoInvalida()
    {
        var usuario = Criar("7", comContextoHttp: false);

        Assert.Throws<SessaoInvalidaException>(() => { _ = usuario.Id; });
    }

    [Theory(DisplayName = "Sub ausente ou que não é um inteiro positivo: sessão inválida")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-3")]
    public void SubInvalido_EhSessaoInvalida(string? sub)
    {
        var usuario = Criar(sub);

        Assert.Throws<SessaoInvalidaException>(() => { _ = usuario.Id; });
    }
}

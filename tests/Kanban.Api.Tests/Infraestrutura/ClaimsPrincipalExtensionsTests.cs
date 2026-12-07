using System.Security.Claims;
using Kanban.Api.Infrastructure;
using Xunit;

namespace Kanban.Api.Tests.Infraestrutura;

[Trait("Camada", "Unidade")]
[Trait("Tecnica", "CaixaBranca")]
public class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal ComSub(string? valor)
    {
        var claims = valor is null ? Array.Empty<Claim>() : new[] { new Claim("sub", valor) };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "teste"));
    }

    [Theory(DisplayName = "O identificador do usuário só vale se for um inteiro positivo")]
    [InlineData("7", 7)]
    [InlineData("1", 1)]
    [InlineData("2147483647", 2147483647)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("+5", null)]
    [InlineData(" 5", null)]
    [InlineData("5.0", null)]
    [InlineData("abc", null)]
    [InlineData("", null)]
    [InlineData("2147483648", null)]
    [InlineData("99999999999999999999", null)]
    [InlineData(null, null)]
    public void ObterUsuarioId_SoAceitaInteiroPositivo(string? sub, int? esperado)
    {
        Assert.Equal(esperado, ComSub(sub).ObterUsuarioId());
    }
}

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Arquitetura")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class AnonimatoDasRotasTests
{
    [Fact(DisplayName = "Só o registro e o login declaram [AllowAnonymous]")]
    public void SoRegistroELoginSaoAnonimos()
    {
        var anonimos = typeof(Program).Assembly.GetTypes()
            .Where(tipo => typeof(ControllerBase).IsAssignableFrom(tipo))
            .SelectMany(tipo => tipo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(metodo =>
                metodo.GetCustomAttribute<AllowAnonymousAttribute>() is not null ||
                metodo.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(metodo => $"{metodo.DeclaringType!.Name}.{metodo.Name}")
            .OrderBy(nome => nome, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "AuthController.Entrar", "AuthController.Registrar" }, anonimos);
    }
}

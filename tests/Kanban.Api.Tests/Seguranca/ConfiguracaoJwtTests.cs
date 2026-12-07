using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Infraestrutura")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "Autenticacao")]
public class ConfiguracaoJwtTests
{
    [Theory(DisplayName = "A API não inicia sem a chave do JWT, ou com uma chave curta demais")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("curta-demais")]
    public void ChaveAusenteOuCurta_ApiNaoInicia(string? chave)
    {
        using var fabricaBase = new WebApplicationFactory<Program>();
        using var fabrica = fabricaBase.WithWebHostBuilder(builder =>
        {
            // Production: não carrega o appsettings.Development.json, que traz uma chave de desenvolvimento
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var valores = new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = "Host=localhost;Database=inexistente;Username=x;Password=x"
                };
                if (chave is not null)
                    valores["Jwt:Key"] = chave;

                config.AddInMemoryCollection(valores);
            });
        });

        var erro = Assert.ThrowsAny<Exception>(() => fabrica.CreateClient());

        Assert.Contains("Key", erro.ToString());
    }
}

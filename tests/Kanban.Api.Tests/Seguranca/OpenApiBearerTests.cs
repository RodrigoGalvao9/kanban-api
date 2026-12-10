using System.Text.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// O documento OpenAPI (e, com ele, o botão Authorize do Swagger UI) precisa descrever a autenticação certa.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
public class OpenApiBearerTests : ApiTestBase
{
    private static readonly string[] RotasPublicas =
    {
        "POST /api/v1/auth/registrar",
        "POST /api/v1/auth/entrar"
    };

    private static readonly string[] Metodos = { "get", "put", "post", "delete", "patch" };

    private async Task<JsonDocument> LerDocumentoAsync() =>
        JsonDocument.Parse(await Client.GetStringAsync("/openapi/v1.json"));

    [Fact(DisplayName = "O documento declara o esquema Bearer (JWT) e o exige globalmente")]
    public async Task DeclaraOEsquemaBearer()
    {
        using var documento = await LerDocumentoAsync();
        var raiz = documento.RootElement;

        var esquema = raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", esquema.GetProperty("type").GetString());
        Assert.Equal("bearer", esquema.GetProperty("scheme").GetString());
        Assert.Equal("JWT", esquema.GetProperty("bearerFormat").GetString());

        var exigenciasGlobais = raiz.GetProperty("security").EnumerateArray();
        Assert.Contains(exigenciasGlobais, exigencia => exigencia.TryGetProperty("Bearer", out _));
    }

    [Fact(DisplayName = "Só o registro e o login dispensam o token no documento; as demais operações o exigem")]
    public async Task SoRegistroELoginDispensamOToken()
    {
        using var documento = await LerDocumentoAsync();
        var falhas = new List<string>();
        var vistas = 0;

        foreach (var caminho in documento.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operacao in caminho.Value.EnumerateObject().Where(o => Metodos.Contains(o.Name)))
            {
                vistas++;
                var nome = $"{operacao.Name.ToUpperInvariant()} {caminho.Name}";
                var temExigenciaPropria = operacao.Value.TryGetProperty("security", out var propria);

                if (RotasPublicas.Contains(nome))
                {
                    // Tem de existir e ser só de exigências vazias, sobrepondo a global
                    if (!temExigenciaPropria || propria.EnumerateArray().Any(e => e.EnumerateObject().Any()))
                        falhas.Add($"{nome}: devia dispensar o token (security com exigência vazia)");
                }
                else if (temExigenciaPropria && !propria.EnumerateArray().Any(e => e.TryGetProperty("Bearer", out _)))
                {
                    falhas.Add($"{nome}: devia exigir o token (Bearer), mas o documento o dispensa");
                }
            }
        }

        Assert.True(vistas >= 16, $"Esperava ao menos 16 operações no OpenAPI, li {vistas}.");
        Assert.Empty(falhas);
    }
}

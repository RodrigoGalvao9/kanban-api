using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Contrato;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Contrato")]
public class ContratoOpenApiTests : ApiTestBase
{
    private const string VariavelDeAtualizacao = "ATUALIZAR_SNAPSHOT";

    private static readonly string[] MetodosHttp =
        { "get", "put", "post", "delete", "patch", "head", "options", "trace" };

    // As 13 operações da especificação: 5 de Quadro, 4 de Coluna e 4 de Cartão
    private static readonly string[] OperacoesDaEspecificacao =
    {
        "POST /api/v1/quadros",
        "GET /api/v1/quadros",
        "GET /api/v1/quadros/{quadroId}",
        "PUT /api/v1/quadros/{quadroId}",
        "DELETE /api/v1/quadros/{quadroId}",
        "POST /api/v1/quadros/{quadroId}/colunas",
        "PUT /api/v1/colunas/{colunaId}",
        "PATCH /api/v1/colunas/{colunaId}/posicao",
        "DELETE /api/v1/colunas/{colunaId}",
        "POST /api/v1/colunas/{colunaId}/cartoes",
        "PUT /api/v1/cartoes/{cartaoId}",
        "PATCH /api/v1/cartoes/{cartaoId}/posicao",
        "DELETE /api/v1/cartoes/{cartaoId}"
    };

    // Acrescentadas depois da especificação original, para o uso com vários usuários
    private static readonly string[] OperacoesDeAutenticacao =
    {
        "POST /api/v1/auth/registrar",
        "POST /api/v1/auth/entrar",
        "GET /api/v1/auth/eu"
    };

    private static readonly JsonSerializerOptions Formatacao = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // só para o diff ficar legível no Git
    };

    // O snapshot fica na pasta do projeto de testes (no código-fonte), e não na pasta de saída
    private static string CaminhoDoSnapshot()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && pasta.GetFiles("Kanban.Api.Tests.csproj").Length == 0)
            pasta = pasta.Parent;

        if (pasta is null)
            throw new InvalidOperationException("Não achei a pasta do projeto de testes.");

        return Path.Combine(pasta.FullName, "Contrato", "openapi.v1.snapshot.json");
    }

    // Mesmo formato sempre: indentado, propriedades na ordem original, quebra de linha \\n
    private static string Normalizar(string json) =>
        JsonNode.Parse(json)!.ToJsonString(Formatacao).Replace("\\r\\n", "\\n") + "\\n";

    private async Task<string> BaixarContratoAsync()
    {
        var resposta = await Client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadAsStringAsync();
    }

    [Fact(DisplayName = "O contrato OpenAPI da API não mudou em relação ao snapshot versionado")]
    public async Task Contrato_NaoMudouSemQuerer()
    {
        var atual = Normalizar(await BaixarContratoAsync());
        var caminho = CaminhoDoSnapshot();

        if (Environment.GetEnvironmentVariable(VariavelDeAtualizacao) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
            await File.WriteAllTextAsync(caminho, atual);
            return; // atualização pedida de propósito: revise o diff no Git
        }

        Assert.True(File.Exists(caminho),
            $"Não existe snapshot. Gere o primeiro rodando com {VariavelDeAtualizacao}=1.");

        var esperado = (await File.ReadAllTextAsync(caminho)).Replace("\\r\\n", "\\n");
        if (esperado == atual)
            return;

        var linhasEsperadas = esperado.Split('\n');
        var linhasAtuais = atual.Split('\n');
        var i = 0;
        while (i < linhasEsperadas.Length && i < linhasAtuais.Length && linhasEsperadas[i] == linhasAtuais[i])
            i++;

        Assert.Fail(
            $"O contrato mudou (primeira diferença na linha {i + 1}).\\n" +
            $"  snapshot: {linhasEsperadas.ElementAtOrDefault(i)?.Trim()}\\n" +
            $"  atual:    {linhasAtuais.ElementAtOrDefault(i)?.Trim()}\\n" +
            $"Se a mudança é intencional, rode com {VariavelDeAtualizacao}=1 e revise o diff no Git.");
    }

    [Fact(DisplayName = "O contrato expõe exatamente as 13 operações da especificação e as de autenticação")]
    public async Task Contrato_ExpoeExatamenteAsOperacoesDaEspecificacao()
    {
        var caminhos = JsonNode.Parse(await BaixarContratoAsync())!["paths"]!.AsObject();

        var encontradas = caminhos
            .SelectMany(caminho => caminho.Value!.AsObject()
                .Where(operacao => MetodosHttp.Contains(operacao.Key))
                .Select(operacao => $"{operacao.Key.ToUpperInvariant()} {caminho.Key}"))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

        var esperadas = OperacoesDaEspecificacao.Concat(OperacoesDeAutenticacao)
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();

        Assert.Equal(esperadas, encontradas);
    }
}
#pragma warning disable xUnit1026

using System.Net;
using System.Text;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Particionamento;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Desenho", "Particionamento")]
public class NomeParticionamentoTests : ParticionamentoBase
{
    // ---------- Classes válidas ----------

    public static IEnumerable<object[]> NomesValidos() => PorRecursoEOperacao(
        Caso("texto simples", "Trabalho", "Trabalho"),
        Caso("com acentos e cedilha", "Ação e Reflexão", "Ação e Reflexão"),
        Caso("com números e símbolos", "Sprint #12 (v2.0)", "Sprint #12 (v2.0)"),
        Caso("com emoji", "Meta", "Meta"),
        Caso("com espaços internos repetidos", "Ideia   nova", "Ideia   nova"),
        Caso("de um único caractere", "A", "A"),
        Caso("com espaços nas pontas (são removidos)", "  Trabalho  ", "Trabalho"));

    [Theory(DisplayName = "Nome válido é aceito (criar: 201, editar: 200) e devolvido já aparado")]
    [MemberData(nameof(NomesValidos))]
    public async Task NomeValido_EAceito(
        string recurso, string operacao, string classe, string enviado, string esperado)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(enviado, 1));

        Assert.Equal(StatusDeSucesso(operacao), resposta.StatusCode);
        var corpo = await CorpoAsync(resposta);
        Assert.Equal(esperado, corpo.GetProperty("nome").GetString());
    }

    // ---------- Classes inválidas ----------

    public static IEnumerable<object[]> NomesInvalidos() => PorRecursoEOperacao(
        Caso("vazio", ""),
        Caso("só espaços", "   "),
        Caso("só tabulação e quebra de linha", "\t\n"),
        Caso("nulo", null));

    [Theory(DisplayName = "Nome inválido (vazio, em branco ou nulo) devolve 400")]
    [MemberData(nameof(NomesInvalidos))]
    public async Task NomeInvalido_Retorna400(
        string recurso, string operacao, string classe, string? nome)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(nome, 1));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory(DisplayName = "Nome ausente no corpo devolve 400")]
    [MemberData(nameof(Alvos))]
    public async Task NomeAusente_Retorna400(string recurso, string operacao)
    {
        var resposta = await EnviarAsync(recurso, operacao, """{ "cor": 1 }""");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    public static IEnumerable<object[]> NomesLongos() => PorRecursoEOperacao(
        Caso("muito acima do limite (300 caracteres)", 300));

    [Theory(DisplayName = "Nome muito acima do limite de 250 caracteres devolve 400")]
    [MemberData(nameof(NomesLongos))]
    public async Task NomeLongo_Retorna400(
        string recurso, string operacao, string classe, int tamanho)
    {
        var resposta = await EnviarAsync(recurso, operacao, Corpo(new string('a', tamanho), 1));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---------- Unicidade: como o nome novo é comparado com o existente ----------

    public static IEnumerable<object[]> ComparacoesDeNome()
    {
        foreach (var recurso in Recursos)
        {
            yield return Caso(recurso, "exatamente igual ao existente", "Trabalho", 409);
            yield return Caso(recurso, "igual, mas com espaços nas pontas", "  Trabalho  ", 409);
            yield return Caso(recurso, "só a caixa (maiúscula/minúscula) difere", "trabalho", 201);
        }
    }

    [Theory(DisplayName = "Unicidade do nome dentro do escopo: comparação com o nome já existente")]
    [MemberData(nameof(ComparacoesDeNome))]
    public async Task Criar_NomeComparadoComOExistente(
        string recurso, string classe, string novoNome, int statusEsperado)
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");

        string url;
        switch (recurso)
        {
            case "quadro":
                url = "/api/v1/quadros";
                break;
            case "coluna":
                await Client.CriarColunaAsync(quadro.Id, "Trabalho");
                url = $"/api/v1/quadros/{quadro.Id}/colunas";
                break;
            default:
                {
                    var coluna = await Client.CriarColunaAsync(quadro.Id, "Base");
                    await Client.CriarCartaoAsync(coluna.Id, "Trabalho");
                    url = $"/api/v1/colunas/{coluna.Id}/cartoes";
                    break;
                }
        }

        var resposta = await Client.PostAsync(
            url, new StringContent(Corpo(novoNome, 1), Encoding.UTF8, "application/json"));

        Assert.Equal(statusEsperado, (int)resposta.StatusCode);
    }
}
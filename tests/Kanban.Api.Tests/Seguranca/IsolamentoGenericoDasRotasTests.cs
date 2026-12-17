using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// Rede de segurança contra regressão: percorre TODAS as operações do documento OpenAPI e confere que cada rota
// que recebe o id de um recurso respeita o dono. Os testes de isolamento por recurso (quadros, colunas, cartões)
// provam o comportamento; este garante que uma rota nova não nasça sem proteção sem que nenhum teste reclame.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "AutorizacaoPorDono")]
public class IsolamentoGenericoDasRotasTests : ApiTestBase
{
    // Operações sem o id de um recurso na rota. Uma operação nova só entra aqui depois de alguém conferir que ela
    // filtra pelo dono (por exemplo, uma listagem nova que devolvesse os dados de todos).
    private static readonly string[] RotasSemIdDeRecurso =
    {
        "GET /api/v1/quadros",         // lista só os quadros do usuário (IsolamentoDeQuadrosTests)
        "POST /api/v1/quadros",        // cria para o usuário do token
        "POST /api/v1/auth/registrar", // anônima
        "POST /api/v1/auth/entrar",    // anônima
        "GET /api/v1/auth/eu"          // devolve o usuário do token
    };

    // Corpo válido das operações que recebem corpo. {n} e os ids ({quadroId}, {colunaId}, {cartaoId}) são trocados
    // na hora. Uma operação nova com corpo precisa de uma linha aqui, senão o teste falha dizendo qual.
    private static readonly Dictionary<string, string> Corpos = new()
    {
        ["PUT /api/v1/quadros/{quadroId}"] = """{"nome":"Renomeado {n}","cor":2}""",
        ["POST /api/v1/quadros/{quadroId}/colunas"] = """{"nome":"Nova {n}","cor":1}""",
        ["PUT /api/v1/colunas/{colunaId}"] = """{"nome":"Renomeada {n}","cor":2}""",
        ["PATCH /api/v1/colunas/{colunaId}/posicao"] = """{"colunaAnteriorId":null,"colunaPosteriorId":null}""",
        ["POST /api/v1/colunas/{colunaId}/cartoes"] = """{"nome":"Novo {n}","cor":1}""",
        ["PUT /api/v1/cartoes/{cartaoId}"] = """{"nome":"Editado {n}","cor":2,"descricao":"d"}""",
        ["PATCH /api/v1/cartoes/{cartaoId}/posicao"] = """{"colunaDestinoId":{colunaId},"cartaoAnteriorId":null,"cartaoPosteriorId":null}"""
    };

    private static readonly string[] Metodos = { "get", "put", "post", "delete", "patch" };

    private static readonly string[] ParametrosConhecidos = { "quadroId", "colunaId", "cartaoId" };

    [Fact(DisplayName = "Em toda rota com id, o recurso de outro usuário responde 404 igual a um id inexistente, e o dono consegue usá-lo")]
    public async Task TodaRotaComId_ProtegeOsDadosDeOutroUsuario()
    {
        var bia = CriarOutroUsuario().Cliente;
        var falhas = new List<string>();
        var verificadas = 0;

        foreach (var (metodo, modeloDaRota, nome, temCorpo) in await LerOperacoesAsync())
        {
            var parametros = Regex.Matches(modeloDaRota, @"\{(\w+)\}").Select(m => m.Groups[1].Value).ToList();

            if (parametros.Count == 0)
            {
                if (!RotasSemIdDeRecurso.Contains(nome))
                    falhas.Add($"{nome}: rota sem id de recurso que não está na lista. Confira que ela filtra pelo dono e acrescente-a em RotasSemIdDeRecurso.");
                continue;
            }

            var desconhecidos = parametros.Where(p => !ParametrosConhecidos.Contains(p)).ToList();
            if (desconhecidos.Count > 0)
            {
                falhas.Add($"{nome}: o parâmetro {string.Join(", ", desconhecidos)} não tem mapeamento. Ensine este teste a criar esse recurso.");
                continue;
            }

            Corpos.TryGetValue(nome, out var corpoModelo);
            if (temCorpo && corpoModelo is null)
            {
                falhas.Add($"{nome}: recebe corpo e não tem corpo de exemplo. Acrescente uma linha em Corpos.");
                continue;
            }

            verificadas++;
            var ids = await CriarRecursosDaAnaAsync(verificadas);
            var inexistentes = ids.ToDictionary(par => par.Key, par => (int.Parse(par.Value) + 100000).ToString());

            // 1) A Bia tenta usar o recurso da Ana. 2) A Bia usa ids que não existem. 3) A Ana, dona, usa o recurso.
            // A Ana vai por último porque uma operação de apagar destrói o recurso.
            var alheio = await EnviarAsync(bia, metodo, modeloDaRota, corpoModelo, ids, verificadas);
            var inexistente = await EnviarAsync(bia, metodo, modeloDaRota, corpoModelo, inexistentes, verificadas);
            var dona = await EnviarAsync(Client, metodo, modeloDaRota, corpoModelo, ids, verificadas);

            if (alheio.StatusCode != HttpStatusCode.NotFound)
                falhas.Add($"{nome}: o recurso de outro usuário devia dar 404, deu {(int)alheio.StatusCode}");
            else if (alheio.StatusCode != inexistente.StatusCode
                     || await alheio.Content.ReadAsStringAsync() != await inexistente.Content.ReadAsStringAsync())
                falhas.Add($"{nome}: o recurso de outro usuário responde diferente de um id inexistente (revela que ele existe)");

            // O controle prova que a rota, o corpo e os ids deste teste estão certos; sem ele, o 404 acima
            // poderia ser só um erro do próprio teste.
            if (!dona.IsSuccessStatusCode)
                falhas.Add($"{nome}: controle falhou: o dono recebeu {(int)dona.StatusCode}, então o teste não prova nada para esta rota");
        }

        Assert.True(verificadas >= 11, $"Esperava verificar ao menos 11 operações com id, verifiquei {verificadas}.");
        Assert.Empty(falhas);
    }

    private async Task<Dictionary<string, string>> CriarRecursosDaAnaAsync(int n)
    {
        var quadro = await Client.CriarQuadroAsync($"Quadro {n}");
        var coluna = await Client.CriarColunaAsync(quadro.Id, $"Coluna {n}");
        var cartao = await Client.CriarCartaoAsync(coluna.Id, $"Cartão {n}");

        return new Dictionary<string, string>
        {
            ["quadroId"] = quadro.Id.ToString(),
            ["colunaId"] = coluna.Id.ToString(),
            ["cartaoId"] = cartao.Id.ToString()
        };
    }

    private static Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, HttpMethod metodo, string modeloDaRota, string? corpoModelo,
        Dictionary<string, string> ids, int n)
    {
        var requisicao = new HttpRequestMessage(metodo, Aplicar(modeloDaRota, ids, n));
        if (corpoModelo is not null)
            requisicao.Content = new StringContent(Aplicar(corpoModelo, ids, n), Encoding.UTF8, "application/json");

        return cliente.SendAsync(requisicao);
    }

    private static string Aplicar(string modelo, Dictionary<string, string> ids, int n)
    {
        var texto = modelo.Replace("{n}", n.ToString());
        foreach (var (nome, valor) in ids)
            texto = texto.Replace("{" + nome + "}", valor);

        return texto;
    }

    // Lê as operações do próprio documento OpenAPI: uma rota nova entra na verificação sem mexer neste teste
    private async Task<List<(HttpMethod Metodo, string Rota, string Nome, bool TemCorpo)>> LerOperacoesAsync()
    {
        using var documento = JsonDocument.Parse(await Client.GetStringAsync("/openapi/v1.json"));
        var operacoes = new List<(HttpMethod, string, string, bool)>();

        foreach (var caminho in documento.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operacao in caminho.Value.EnumerateObject().Where(o => Metodos.Contains(o.Name)))
            {
                var metodo = new HttpMethod(operacao.Name.ToUpperInvariant());
                operacoes.Add((metodo, caminho.Name, $"{metodo.Method} {caminho.Name}",
                    operacao.Value.TryGetProperty("requestBody", out _)));
            }
        }

        return operacoes;
    }
}

using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// Cada teste cria a sua própria fábrica, com limites pequenos, para poder esgotá-los sem esperar.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "ForcaBruta")]
public class LimiteDeTaxaTests
{
    private const string Entrar = "/api/v1/auth/entrar";
    private const string Registrar = "/api/v1/auth/registrar";
    private const string Senha = "uma-senha-valida-123";

    private static KanbanApiFactory CriarFabrica(int login = 3, int registro = 2, int global = 1000) =>
        new("Development", new Dictionary<string, string?>
        {
            ["LimitesDeTaxa:Login:Limite"] = login.ToString(),
            ["LimitesDeTaxa:Login:JanelaSegundos"] = "60",
            ["LimitesDeTaxa:Registro:Limite"] = registro.ToString(),
            ["LimitesDeTaxa:Registro:JanelaSegundos"] = "60",
            ["LimitesDeTaxa:Global:Limite"] = global.ToString(),
            ["LimitesDeTaxa:Global:JanelaSegundos"] = "60"
        });

    private static Task<HttpResponseMessage> TentarEntrarAsync(
        HttpClient cliente, string email = "ninguem@exemplo.com", string senha = "senha-errada-123", string? ip = null)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Post, Entrar) { Content = JsonContent.Create(new { email, senha }) };
        if (ip is not null)
            requisicao.Headers.Add(IpDeTesteStartupFilter.Cabecalho, ip);

        return cliente.SendAsync(requisicao);
    }

    private static async Task GastarOLimiteDeLoginAsync(HttpClient cliente, int tentativas, string? ip = null)
    {
        for (var i = 0; i < tentativas; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await TentarEntrarAsync(cliente, ip: ip)).StatusCode);
    }

    [Fact(DisplayName = "Login: passou do limite, a resposta é 429 com Retry-After e uma mensagem genérica")]
    public async Task Login_AposOLimite_Retorna429()
    {
        using var fabrica = CriarFabrica(login: 3);
        using var cliente = fabrica.CreateClient();
        await GastarOLimiteDeLoginAsync(cliente, 3);

        var resposta = await TentarEntrarAsync(cliente);

        Assert.Equal(HttpStatusCode.TooManyRequests, resposta.StatusCode);
        Assert.True(resposta.Headers.RetryAfter?.Delta?.TotalSeconds > 0, "esperava o cabeçalho Retry-After");
        var erro = await resposta.Content.ReadFromJsonAsync<ErroResposta>();
        Assert.Equal(429, erro!.Status);
        Assert.Equal("Muitas requisições", erro.Title);
    }

    [Fact(DisplayName = "Login: depois do limite nem as credenciais certas passam (não dá para continuar adivinhando)")]
    public async Task Login_AposOLimite_BloqueiaMesmoComSenhaCerta()
    {
        using var fabrica = CriarFabrica(login: 3);
        using var cliente = fabrica.CreateClient();
        await cliente.RegistrarUsuarioAsync("ana@exemplo.com", Senha);
        await GastarOLimiteDeLoginAsync(cliente, 3, ip: null);

        var comSenhaCerta = await TentarEntrarAsync(cliente, "ana@exemplo.com", Senha);

        Assert.Equal(HttpStatusCode.TooManyRequests, comSenhaCerta.StatusCode);
    }

    [Fact(DisplayName = "Cadastro: passou do limite, a resposta é 429")]
    public async Task Registro_AposOLimite_Retorna429()
    {
        using var fabrica = CriarFabrica(registro: 2);
        using var cliente = fabrica.CreateClient();

        var primeiro = await cliente.PostAsJsonAsync(Registrar, new { email = "a@exemplo.com", senha = Senha });
        var segundo = await cliente.PostAsJsonAsync(Registrar, new { email = "b@exemplo.com", senha = Senha });
        var terceiro = await cliente.PostAsJsonAsync(Registrar, new { email = "c@exemplo.com", senha = Senha });

        Assert.Equal(HttpStatusCode.Created, primeiro.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segundo.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, terceiro.StatusCode);
    }

    [Fact(DisplayName = "O limite do login não bloqueia o cadastro nem o uso da API por quem já está logado")]
    public async Task OsLimitesSaoIndependentes()
    {
        using var fabrica = CriarFabrica(login: 3, registro: 2);
        using var cliente = fabrica.CreateClient();
        await GastarOLimiteDeLoginAsync(cliente, 3);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await TentarEntrarAsync(cliente)).StatusCode);

        var cadastro = await cliente.PostAsJsonAsync(Registrar, new { email = "ana@exemplo.com", senha = Senha });
        using var logado = fabrica.CriarSessao().Cliente;
        var quadros = await logado.GetAsync("/api/v1/quadros");

        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        Assert.Equal(HttpStatusCode.OK, quadros.StatusCode);
    }

    [Fact(DisplayName = "Cada IP tem o seu limite: um IP esgotado não bloqueia outro")]
    public async Task IpsDiferentes_TemLimitesSeparados()
    {
        using var fabrica = CriarFabrica(login: 3);
        using var cliente = fabrica.CreateClient();
        await GastarOLimiteDeLoginAsync(cliente, 3, ip: "10.0.0.1");

        var mesmoIp = await TentarEntrarAsync(cliente, ip: "10.0.0.1");
        var outroIp = await TentarEntrarAsync(cliente, ip: "10.0.0.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, mesmoIp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, outroIp.StatusCode);
    }

    [Fact(DisplayName = "IPv4 e o mesmo endereço escrito como IPv6 mapeado contam como um cliente só")]
    public async Task Ipv4MapeadoParaIpv6_ContaComoOMesmoCliente()
    {
        using var fabrica = CriarFabrica(login: 3);
        using var cliente = fabrica.CreateClient();
        await GastarOLimiteDeLoginAsync(cliente, 3, ip: "10.0.0.5");

        var mapeado = await TentarEntrarAsync(cliente, ip: "::ffff:10.0.0.5");

        Assert.Equal(HttpStatusCode.TooManyRequests, mapeado.StatusCode);
    }

    [Fact(DisplayName = "No IPv6, todo o bloco /64 conta como um cliente só; outro bloco tem limite próprio")]
    public async Task Ipv6_ContaPeloBlocoDe64()
    {
        using var fabrica = CriarFabrica(login: 3);
        using var cliente = fabrica.CreateClient();
        await GastarOLimiteDeLoginAsync(cliente, 3, ip: "2001:db8:0:0::1");

        var mesmoBloco = await TentarEntrarAsync(cliente, ip: "2001:db8:0:0::2");
        var outroBloco = await TentarEntrarAsync(cliente, ip: "2001:db8:0:1::1");

        Assert.Equal(HttpStatusCode.TooManyRequests, mesmoBloco.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, outroBloco.StatusCode);
    }

    [Fact(DisplayName = "O teto geral vale para qualquer rota")]
    public async Task LimiteGlobal_ValeParaQualquerRota()
    {
        using var fabrica = CriarFabrica(global: 5);
        using var cliente = fabrica.CreateClient();

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/openapi/v1.json")).StatusCode);

        var excedente = await cliente.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.TooManyRequests, excedente.StatusCode);
    }
}

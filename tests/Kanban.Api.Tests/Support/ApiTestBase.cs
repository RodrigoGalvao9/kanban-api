using Kanban.Api.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;

namespace Kanban.Api.Tests.Support;

public abstract class ApiTestBase : IDisposable
{
    private static readonly ConcurrentDictionary<(Type Classe, string Ambiente), Lazy<KanbanApiFactory>> Fabricas = new();

    private readonly KanbanApiFactory _factory;
    private readonly bool _compartilharFabrica;

    private readonly UsuarioDeTeste? _usuarioLogado;

    // Por padrão, já autenticado como um usuário novo: quase todos os testes são sobre dados, que exigem login.
    // Os testes do próprio login e do cadastro pedem autenticar: false, para partirem de um banco sem usuários.
    protected HttpClient Client { get; }

    protected UsuarioDeTeste UsuarioLogado =>
        _usuarioLogado ?? throw new InvalidOperationException("Este teste foi criado com autenticar: false.");

    protected ApiTestBase(string ambiente = "Development", bool compartilharFabrica = true, bool autenticar = true)
    {
        _compartilharFabrica = compartilharFabrica;
        if (compartilharFabrica)
        {
            var chave = (GetType(), ambiente);
            _factory = Fabricas.GetOrAdd(chave, static chave =>
                new Lazy<KanbanApiFactory>(() => new KanbanApiFactory(chave.Ambiente)))
                .Value;
        }
        else
        {
            _factory = new KanbanApiFactory(ambiente);
        }

        _factory.LimparBanco();

        if (autenticar)
        {
            var sessao = _factory.CriarSessao();
            Client = sessao.Cliente;
            _usuarioLogado = sessao.Usuario;
        }
        else
        {
            Client = _factory.CreateClient();
        }
    }

    // Outro usuário, também com token, para provar que os dados de um não vazam para o outro
    protected SessaoDeTeste CriarOutroUsuario() => _factory.CriarSessao();

    // Um cliente sem token, para provar que uma rota recusa quem não fez login
    protected HttpClient CriarClienteAnonimo() => _factory.CreateClient();

    // Lê o banco de teste (para testes de caixa-cinza)
    protected async Task<T> LerBancoAsync<T>(Func<KanbanDbContext, Task<T>> consulta)
    {
        using var escopo = _factory.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<KanbanDbContext>();
        return await consulta(db);
    }

    // Altera o banco de teste direto, para montar cenários difíceis de criar pela API
    protected async Task AlterarBancoAsync(Func<KanbanDbContext, Task> acao)
    {
        using var escopo = _factory.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<KanbanDbContext>();
        await acao(db);
    }

    public void Dispose()
    {
        Client.Dispose();
        if (!_compartilharFabrica)
            _factory.Dispose();
    }
}
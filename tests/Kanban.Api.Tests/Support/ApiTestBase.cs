using Kanban.Api.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;

namespace Kanban.Api.Tests.Support;

public abstract class ApiTestBase : IDisposable
{
    private static readonly ConcurrentDictionary<(Type Classe, string Ambiente), Lazy<KanbanApiFactory>> Fabricas = new();

    private readonly KanbanApiFactory _factory;
    private readonly bool _compartilharFabrica;

    protected HttpClient Client { get; }

    protected ApiTestBase(string ambiente = "Development", bool compartilharFabrica = true)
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

        Client = _factory.CreateClient();
        _factory.LimparBanco();
    }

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
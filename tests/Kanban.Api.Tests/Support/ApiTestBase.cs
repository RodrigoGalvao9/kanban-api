using Kanban.Api.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kanban.Api.Tests.Support;

public abstract class ApiTestBase : IDisposable
{
    private readonly KanbanApiFactory _factory = new();

    protected HttpClient Client { get; }

    protected ApiTestBase()
    {
        Client = _factory.CreateClient();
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
        _factory.Dispose();
    }
}
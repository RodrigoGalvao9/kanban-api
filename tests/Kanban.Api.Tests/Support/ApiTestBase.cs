namespace Kanban.Api.Tests.Support;

public abstract class ApiTestBase : IDisposable
{
    private readonly KanbanApiFactory _factory = new();

    protected HttpClient Client { get; }

    protected ApiTestBase()
    {
        Client = _factory.CreateClient();
    }

    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
    }
}
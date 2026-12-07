namespace Kanban.Api.Tests.Support;

// Relógio parado, para testar a validade dos tokens sem esperar.
public sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;
}

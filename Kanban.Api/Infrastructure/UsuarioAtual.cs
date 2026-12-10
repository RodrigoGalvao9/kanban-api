using Kanban.Api.Application;
using Kanban.Api.Application.Excecoes;

namespace Kanban.Api.Infrastructure;

// O usuário vem sempre do token já validado; nunca do corpo, da rota ou de um cabeçalho que o cliente controle.
public sealed class UsuarioAtual : IUsuarioAtual
{
    private readonly IHttpContextAccessor _http;

    public UsuarioAtual(IHttpContextAccessor http)
    {
        _http = http;
    }

    public int Id => _http.HttpContext?.User.ObterUsuarioId() ?? throw new SessaoInvalidaException();
}

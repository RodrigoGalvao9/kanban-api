using Kanban.Api.Application;

namespace Kanban.Api.Tests.Support;

// Um usuário atual de mentira, para os testes que chamam os services sem passar pelo HTTP
public sealed class UsuarioAtualFixo(int id) : IUsuarioAtual
{
    public int Id => id;
}

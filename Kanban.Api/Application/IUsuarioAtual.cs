namespace Kanban.Api.Application;

// Quem está fazendo a requisição. Lança SessaoInvalidaException se a requisição não identifica um usuário.
public interface IUsuarioAtual
{
    int Id { get; }
}

namespace Kanban.Api.Application;

// Quem está fazendo a requisição. Hoje só o QuadroService usa, para dar dono ao quadro criado.
public interface IUsuarioAtual
{
    Task<int> ObterIdAsync();
}

namespace Kanban.Api.Application.Excecoes;

// Mensagem única para "e-mail inexistente" e "senha errada": quem tenta entrar não descobre qual dos dois falhou.
public class CredenciaisInvalidasException : Exception
{
    public CredenciaisInvalidasException() : base("E-mail ou senha inválidos.") { }
}

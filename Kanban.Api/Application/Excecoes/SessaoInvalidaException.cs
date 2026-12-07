namespace Kanban.Api.Application.Excecoes;

// O token é válido, mas não leva a um usuário que exista (conta apagada, ou identificador que não é um número).
public class SessaoInvalidaException : Exception
{
    public SessaoInvalidaException() : base("Sessão inválida.") { }
}

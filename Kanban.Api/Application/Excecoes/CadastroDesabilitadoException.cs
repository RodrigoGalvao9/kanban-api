namespace Kanban.Api.Application.Excecoes;

public class CadastroDesabilitadoException : Exception
{
    public CadastroDesabilitadoException() : base("O cadastro de novos usuários está desabilitado.") { }
}

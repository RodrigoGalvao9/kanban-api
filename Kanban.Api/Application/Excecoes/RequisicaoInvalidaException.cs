namespace Kanban.Api.Application.Excecoes;

public class RequisicaoInvalidaException : Exception
{
    public RequisicaoInvalidaException(string mensagem) : base(mensagem) { }
}
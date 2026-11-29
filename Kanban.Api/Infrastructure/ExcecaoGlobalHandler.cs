using Kanban.Api.Application.Excecoes;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Kanban.Api.Infrastructure;

public class ExcecaoGlobalHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, titulo) = exception switch
        {
            NaoEncontradoException => (StatusCodes.Status404NotFound, "Recurso não encontrado"),
            ConflitoException => (StatusCodes.Status409Conflict, "Conflito"),
            RequisicaoInvalidaException => (StatusCodes.Status400BadRequest, "Requisição inválida"),
            _ => (0, string.Empty)
        };

        if (status == 0)
            return false; // não é uma exceção nossa: segue o tratamento padrão (500)

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = exception.Message
        }, cancellationToken);

        return true; // tratada
    }
}
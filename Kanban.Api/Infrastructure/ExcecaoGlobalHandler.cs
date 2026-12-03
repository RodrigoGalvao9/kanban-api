using Kanban.Api.Application.Excecoes;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Kanban.Api.Infrastructure;

public class ExcecaoGlobalHandler : IExceptionHandler
{
    private const string DetalheConflito = "Já existe um recurso com os dados informados.";
    private readonly System.Text.Json.JsonSerializerOptions _jsonOptions;

    public ExcecaoGlobalHandler(IOptions<HttpJsonOptions> jsonOptions)
    {
        _jsonOptions = jsonOptions.Value.SerializerOptions;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, titulo) = exception switch
        {
            NaoEncontradoException => (StatusCodes.Status404NotFound, "Recurso não encontrado"),
            ConflitoException => (StatusCodes.Status409Conflict, "Conflito"),
            RequisicaoInvalidaException => (StatusCodes.Status400BadRequest, "Requisição inválida"),
            // Erros de requisição detectados pelo servidor (ex.: corpo grande demais = 413)
            BadHttpRequestException erroDoServidor => (erroDoServidor.StatusCode, "Requisição inválida"),
            _ => (0, string.Empty)
        };

        if (status == 0)
            return false; // não é uma exceção nossa: segue o tratamento padrão (500)

        // Não exponha mensagens específicas em conflitos; preserve o detalhe das demais exceções conhecidas.
        var detalhe = exception switch
        {
            BadHttpRequestException => "A requisição não pôde ser processada.",
            ConflitoException => DetalheConflito,
            _ => exception.Message
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe
        }, cancellationToken);

        return true;
    }
}
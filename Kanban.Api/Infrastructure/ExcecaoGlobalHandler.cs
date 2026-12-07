using Kanban.Api.Application.Excecoes;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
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
            CredenciaisInvalidasException or SessaoInvalidaException => (StatusCodes.Status401Unauthorized, "Não autenticado"),
            CadastroDesabilitadoException => (StatusCodes.Status403Forbidden, "Acesso negado"),
            // Duas requisições simultâneas passaram pela checagem prévia e o índice único do banco barrou a segunda
            DbUpdateException erroDeBanco when EhViolacaoDeUnicidade(erroDeBanco)
                => (StatusCodes.Status409Conflict, "Conflito"),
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
            ConflitoException or DbUpdateException => DetalheConflito,
            _ => exception.Message
        };

        if (status == StatusCodes.Status401Unauthorized)
            httpContext.Response.Headers.WWWAuthenticate = "Bearer";

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = detalhe
        }, cancellationToken);

        return true;
    }

    private static bool EhViolacaoDeUnicidade(DbUpdateException erro) =>
        erro.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;
}
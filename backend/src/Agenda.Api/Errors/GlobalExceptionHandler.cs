using Agenda.Application.Common.Exceptions;
using Agenda.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Errors;

/// <summary>
/// Converte exceções de domínio/aplicação em ProblemDetails (RFC 7807).
/// Exceções inesperadas viram 500 genérico, sem vazar detalhes internos.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public const string UnexpectedErrorDetail = "Ocorreu um erro inesperado.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = Map(exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Erro não tratado em {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Map(Exception exception) => exception switch
    {
        RequestValidationException ex => Validation(ex.Errors.ToDictionary(e => e.Key, e => e.Value)),
        DomainValidationException ex => Validation(new Dictionary<string, string[]> { [ex.Field] = [ex.Message] }),
        AuthenticationFailedException ex => Problem(StatusCodes.Status401Unauthorized, "Não autenticado.", ex.Message),
        NotFoundException ex => Problem(StatusCodes.Status404NotFound, "Recurso não encontrado.", ex.Message),
        ConflictException ex => Problem(StatusCodes.Status409Conflict, "Conflito.", ex.Message),
        _ => Problem(StatusCodes.Status500InternalServerError, "Erro interno.", UnexpectedErrorDetail),
    };

    private static ValidationProblemDetails Validation(IDictionary<string, string[]> errors) => new(errors)
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "Dados inválidos.",
    };

    private static ProblemDetails Problem(int status, string title, string detail) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
    };
}

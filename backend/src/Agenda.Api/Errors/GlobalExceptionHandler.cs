using Microsoft.AspNetCore.Diagnostics;

namespace Agenda.Api.Errors;

/// <summary>Converte exceções em ProblemDetails (preenchido na próxima tarefa).</summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        => ValueTask.FromResult(false);
}

using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Agenda.Application.Common.Behaviors;

/// <summary>
/// Loga nome e duração de cada request. Não loga o conteúdo: comandos de autenticação carregam senha.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken);
            logger.LogInformation("{Request} concluído em {ElapsedMs} ms", requestName, stopwatch.ElapsedMilliseconds);
            return response;
        }
        catch (Exception ex)
        {
            logger.LogWarning("{Request} falhou em {ElapsedMs} ms: {Error}", requestName, stopwatch.ElapsedMilliseconds, ex.GetType().Name);
            throw;
        }
    }
}

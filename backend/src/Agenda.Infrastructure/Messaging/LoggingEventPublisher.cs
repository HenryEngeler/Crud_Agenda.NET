using Agenda.Application.Abstractions;
using Agenda.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Messaging;

/// <summary>Publicador provisório: só registra os eventos no log. Substituído pelo RabbitMQ no lote 5.</summary>
public sealed class LoggingEventPublisher(ILogger<LoggingEventPublisher> logger) : IEventPublisher
{
    public Task PublishAsync(IReadOnlyCollection<IDomainEvent> events, CancellationToken ct)
    {
        foreach (var domainEvent in events)
            logger.LogInformation("Evento de domínio {EventType}", domainEvent.GetType().Name);

        return Task.CompletedTask;
    }
}

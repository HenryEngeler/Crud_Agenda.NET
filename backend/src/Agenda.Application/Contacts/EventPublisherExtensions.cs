using Agenda.Application.Abstractions;
using Agenda.Domain.Common;

namespace Agenda.Application.Contacts;

public static class EventPublisherExtensions
{
    /// <summary>
    /// Publica os eventos pendentes do agregado (se houver) e os descarta. Chamar só após o commit.
    /// Usa <see cref="CancellationToken.None"/> de propósito: depois que o dado foi gravado, o cancelamento
    /// da request (ex.: cliente fechou a aba) não pode fazer a auditoria se perder.
    /// </summary>
    public static async Task PublishAndClearAsync(this IEventPublisher publisher, AggregateRoot aggregate)
    {
        if (aggregate.DomainEvents.Count == 0)
            return;

        await publisher.PublishAsync(aggregate.DomainEvents.ToList(), CancellationToken.None);
        aggregate.ClearDomainEvents();
    }
}

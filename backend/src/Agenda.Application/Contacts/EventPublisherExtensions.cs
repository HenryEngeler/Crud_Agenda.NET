using Agenda.Application.Abstractions;
using Agenda.Domain.Common;

namespace Agenda.Application.Contacts;

public static class EventPublisherExtensions
{
    /// <summary>Publica os eventos pendentes do agregado (se houver) e os descarta. Chamar só após o commit.</summary>
    public static async Task PublishAndClearAsync(this IEventPublisher publisher, AggregateRoot aggregate, CancellationToken ct)
    {
        if (aggregate.DomainEvents.Count == 0)
            return;

        await publisher.PublishAsync(aggregate.DomainEvents.ToList(), ct);
        aggregate.ClearDomainEvents();
    }
}

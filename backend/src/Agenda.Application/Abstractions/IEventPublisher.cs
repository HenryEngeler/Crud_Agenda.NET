using Agenda.Domain.Common;

namespace Agenda.Application.Abstractions;

public interface IEventPublisher
{
    /// <summary>Publica eventos já confirmados no banco. Implementações não lançam: falhas são logadas.</summary>
    Task PublishAsync(IReadOnlyCollection<IDomainEvent> events, CancellationToken ct);
}

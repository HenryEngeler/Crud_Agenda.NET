namespace Agenda.Domain.Common;

public interface IDomainEvent
{
    DateTime OccurredAt { get; }
}

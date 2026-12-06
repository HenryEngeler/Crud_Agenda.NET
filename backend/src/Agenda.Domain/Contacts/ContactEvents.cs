using Agenda.Domain.Common;

namespace Agenda.Domain.Contacts;

public sealed record ContactCreated(
    Guid ContactId, Guid UserId, string Name, string Email, string Phone, bool IsFavorite, DateTime OccurredAt) : IDomainEvent;

public sealed record ContactUpdated(
    Guid ContactId, Guid UserId, string Name, string Email, string Phone, DateTime OccurredAt) : IDomainEvent;

public sealed record ContactFavoriteToggled(
    Guid ContactId, Guid UserId, bool IsFavorite, DateTime OccurredAt) : IDomainEvent;

public sealed record ContactDeleted(
    Guid ContactId, Guid UserId, DateTime OccurredAt) : IDomainEvent;

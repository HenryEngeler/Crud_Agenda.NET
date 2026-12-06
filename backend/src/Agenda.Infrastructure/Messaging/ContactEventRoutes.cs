using Agenda.Domain.Common;
using Agenda.Domain.Contacts;

namespace Agenda.Infrastructure.Messaging;

/// <summary>Mapeia cada evento de domínio para a routing key e o nome da ação gravada no histórico.</summary>
public static class ContactEventRoutes
{
    public static readonly IReadOnlySet<string> Actions =
        new HashSet<string>(["Created", "Updated", "FavoriteToggled", "Deleted"], StringComparer.Ordinal);

    public static (string RoutingKey, string Action) For(IDomainEvent domainEvent) => domainEvent switch
    {
        ContactCreated => ("contact.created", "Created"),
        ContactUpdated => ("contact.updated", "Updated"),
        ContactFavoriteToggled => ("contact.favorite-toggled", "FavoriteToggled"),
        ContactDeleted => ("contact.deleted", "Deleted"),
        _ => throw new ArgumentOutOfRangeException(nameof(domainEvent), domainEvent.GetType().Name, "Evento sem rota."),
    };
}

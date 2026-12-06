namespace Agenda.Application.Contacts;

/// <param name="Action">Created, Updated, FavoriteToggled ou Deleted.</param>
/// <param name="Payload">Evento serializado em JSON.</param>
public sealed record ContactHistoryEntryDto(Guid Id, string Action, string Payload, DateTime OccurredAt);

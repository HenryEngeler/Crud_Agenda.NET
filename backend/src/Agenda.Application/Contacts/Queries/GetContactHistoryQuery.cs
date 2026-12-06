using MediatR;

namespace Agenda.Application.Contacts.Queries;

/// <summary>Histórico de auditoria (C10). Continua disponível após a exclusão do contato.</summary>
public sealed record GetContactHistoryQuery(Guid Id) : IRequest<IReadOnlyList<ContactHistoryEntryDto>>;

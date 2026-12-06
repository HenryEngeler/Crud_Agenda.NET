using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Queries;

namespace Agenda.Application.Abstractions;

/// <summary>Leituras otimizadas (lado de consulta do CQRS); sempre filtradas pelo dono.</summary>
public interface IContactQueries
{
    Task<PagedResult<ContactDto>> ListAsync(Guid userId, GetContactsQuery query, CancellationToken ct);

    Task<ContactDto?> GetByIdAsync(Guid userId, Guid contactId, CancellationToken ct);

    Task<IReadOnlyList<ContactHistoryEntryDto>> GetHistoryAsync(Guid userId, Guid contactId, CancellationToken ct);
}

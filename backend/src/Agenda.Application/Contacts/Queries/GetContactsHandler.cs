using Agenda.Application.Abstractions;
using Agenda.Application.Common.Models;
using MediatR;

namespace Agenda.Application.Contacts.Queries;

public sealed class GetContactsHandler(IContactQueries queries, ICurrentUser currentUser)
    : IRequestHandler<GetContactsQuery, PagedResult<ContactDto>>
{
    public Task<PagedResult<ContactDto>> Handle(GetContactsQuery request, CancellationToken ct)
        => queries.ListAsync(currentUser.UserId, request, ct);
}

using Agenda.Application.Abstractions;
using MediatR;

namespace Agenda.Application.Contacts.Queries;

public sealed class GetContactHistoryHandler(IContactQueries queries, ICurrentUser currentUser)
    : IRequestHandler<GetContactHistoryQuery, IReadOnlyList<ContactHistoryEntryDto>>
{
    public Task<IReadOnlyList<ContactHistoryEntryDto>> Handle(GetContactHistoryQuery request, CancellationToken ct)
        => queries.GetHistoryAsync(currentUser.UserId, request.Id, ct);
}

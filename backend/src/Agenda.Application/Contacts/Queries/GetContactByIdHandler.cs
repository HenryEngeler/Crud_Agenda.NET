using Agenda.Application.Abstractions;
using Agenda.Domain.Exceptions;
using MediatR;

namespace Agenda.Application.Contacts.Queries;

public sealed class GetContactByIdHandler(IContactQueries queries, ICurrentUser currentUser)
    : IRequestHandler<GetContactByIdQuery, ContactDto>
{
    public async Task<ContactDto> Handle(GetContactByIdQuery request, CancellationToken ct)
        => await queries.GetByIdAsync(currentUser.UserId, request.Id, ct)
           ?? throw new NotFoundException("Contato", request.Id);
}

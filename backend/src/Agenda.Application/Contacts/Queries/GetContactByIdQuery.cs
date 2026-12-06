using MediatR;

namespace Agenda.Application.Contacts.Queries;

public sealed record GetContactByIdQuery(Guid Id) : IRequest<ContactDto>;

using MediatR;

namespace Agenda.Application.Contacts.Delete;

public sealed record DeleteContactCommand(Guid Id) : IRequest;

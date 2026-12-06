using MediatR;

namespace Agenda.Application.Contacts.Create;

public sealed record CreateContactCommand(string? Name, string? Email, string? Phone, bool IsFavorite)
    : IRequest<ContactDto>;

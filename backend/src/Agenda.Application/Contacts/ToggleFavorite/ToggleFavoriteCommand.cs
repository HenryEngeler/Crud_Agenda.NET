using MediatR;

namespace Agenda.Application.Contacts.ToggleFavorite;

public sealed record ToggleFavoriteCommand(Guid Id) : IRequest<ContactDto>;

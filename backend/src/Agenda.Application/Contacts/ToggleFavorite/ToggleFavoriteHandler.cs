using Agenda.Application.Abstractions;
using MediatR;

namespace Agenda.Application.Contacts.ToggleFavorite;

public sealed class ToggleFavoriteHandler(
    IContactRepository contacts,
    IUnitOfWork unitOfWork,
    IEventPublisher publisher,
    ICurrentUser currentUser,
    IDateTimeProvider clock) : IRequestHandler<ToggleFavoriteCommand, ContactDto>
{
    public async Task<ContactDto> Handle(ToggleFavoriteCommand request, CancellationToken ct)
    {
        var contact = await contacts.GetOwnedAsync(request.Id, currentUser.UserId, ct);

        contact.ToggleFavorite(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(ct);
        await publisher.PublishAndClearAsync(contact, ct);

        return contact.ToDto();
    }
}

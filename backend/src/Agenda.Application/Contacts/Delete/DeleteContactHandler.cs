using Agenda.Application.Abstractions;
using MediatR;

namespace Agenda.Application.Contacts.Delete;

public sealed class DeleteContactHandler(
    IContactRepository contacts,
    IUnitOfWork unitOfWork,
    IEventPublisher publisher,
    ICurrentUser currentUser,
    IDateTimeProvider clock) : IRequestHandler<DeleteContactCommand>
{
    public async Task Handle(DeleteContactCommand request, CancellationToken ct)
    {
        var contact = await contacts.GetOwnedAsync(request.Id, currentUser.UserId, ct);

        contact.MarkAsDeleted(clock.UtcNow);
        contacts.Remove(contact);

        await unitOfWork.SaveChangesAsync(ct);
        await publisher.PublishAndClearAsync(contact, ct);
    }
}

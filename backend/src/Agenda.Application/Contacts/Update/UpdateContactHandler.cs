using Agenda.Application.Abstractions;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using MediatR;

namespace Agenda.Application.Contacts.Update;

public sealed class UpdateContactHandler(
    IContactRepository contacts,
    IUnitOfWork unitOfWork,
    IEventPublisher publisher,
    ICurrentUser currentUser,
    IDateTimeProvider clock) : IRequestHandler<UpdateContactCommand, ContactDto>
{
    public async Task<ContactDto> Handle(UpdateContactCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var contact = await contacts.GetOwnedAsync(request.Id, userId, ct);
        contacts.SetExpectedVersion(contact, request.Version);

        var name = PersonName.Create(request.Name);
        var email = EmailAddress.Create(request.Email);
        var phone = PhoneNumber.Create(request.Phone);

        if (await contacts.EmailInUseAsync(userId, email, exceptContactId: contact.Id, ct))
            throw new ConflictException("Você já possui um contato com este e-mail.");

        if (await contacts.PhoneInUseAsync(userId, phone, exceptContactId: contact.Id, ct))
            throw new ConflictException("Você já possui um contato com este telefone.");

        contact.Update(name, email, phone, clock.UtcNow);

        await unitOfWork.SaveChangesAsync(ct);
        await publisher.PublishAndClearAsync(contact, ct);

        return contact.ToDto();
    }
}

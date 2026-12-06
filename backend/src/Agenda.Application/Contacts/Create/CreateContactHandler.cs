using Agenda.Application.Abstractions;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using MediatR;

namespace Agenda.Application.Contacts.Create;

public sealed class CreateContactHandler(
    IContactRepository contacts,
    IUnitOfWork unitOfWork,
    IEventPublisher publisher,
    ICurrentUser currentUser,
    IDateTimeProvider clock) : IRequestHandler<CreateContactCommand, ContactDto>
{
    public async Task<ContactDto> Handle(CreateContactCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var name = PersonName.Create(request.Name);
        var email = EmailAddress.Create(request.Email);
        var phone = PhoneNumber.Create(request.Phone);

        if (await contacts.EmailInUseAsync(userId, email, exceptContactId: null, ct))
            throw new ConflictException("Você já possui um contato com este e-mail.");

        if (await contacts.PhoneInUseAsync(userId, phone, exceptContactId: null, ct))
            throw new ConflictException("Você já possui um contato com este telefone.");

        var contact = Contact.Create(userId, name, email, phone, request.IsFavorite, clock.UtcNow);
        contacts.Add(contact);

        await unitOfWork.SaveChangesAsync(ct);
        await publisher.PublishAsync(contact.DomainEvents.ToList(), ct);
        contact.ClearDomainEvents();

        return contact.ToDto();
    }
}

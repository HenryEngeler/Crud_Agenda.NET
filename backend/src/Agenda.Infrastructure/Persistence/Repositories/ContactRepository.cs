using Agenda.Application.Abstractions;
using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

public sealed class ContactRepository(AgendaDbContext db) : IContactRepository
{
    public Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct)
        => db.Contacts.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> EmailInUseAsync(Guid userId, EmailAddress email, Guid? exceptContactId, CancellationToken ct)
        => db.Contacts.AnyAsync(
            c => c.UserId == userId && c.Email == email && (exceptContactId == null || c.Id != exceptContactId), ct);

    public Task<bool> PhoneInUseAsync(Guid userId, PhoneNumber phone, Guid? exceptContactId, CancellationToken ct)
        => db.Contacts.AnyAsync(
            c => c.UserId == userId && c.Phone == phone && (exceptContactId == null || c.Id != exceptContactId), ct);

    public void Add(Contact contact) => db.Contacts.Add(contact);

    public void Remove(Contact contact) => db.Contacts.Remove(contact);

    public void SetExpectedVersion(Contact contact, uint version)
        => db.Entry(contact).Property(c => c.Version).OriginalValue = version;
}

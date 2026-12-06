using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;

namespace Agenda.Application.Abstractions;

/// <summary>Persistência do agregado <see cref="Contact"/> (lado de escrita do CQRS).</summary>
public interface IContactRepository
{
    Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct);

    Task<bool> EmailInUseAsync(Guid userId, EmailAddress email, Guid? exceptContactId, CancellationToken ct);

    Task<bool> PhoneInUseAsync(Guid userId, PhoneNumber phone, Guid? exceptContactId, CancellationToken ct);

    void Add(Contact contact);

    void Remove(Contact contact);

    /// <summary>Informa a versão que o cliente leu; se o registro mudou desde então, o commit falha com conflito.</summary>
    void SetExpectedVersion(Contact contact, uint version);
}

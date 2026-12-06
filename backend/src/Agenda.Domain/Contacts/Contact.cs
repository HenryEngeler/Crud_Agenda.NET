using Agenda.Domain.Common;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;

namespace Agenda.Domain.Contacts;

/// <summary>Contato da agenda de um usuário. Toda mudança gera um evento de domínio (auditoria).</summary>
public sealed class Contact : AggregateRoot
{
    public Guid UserId { get; private set; }
    public PersonName Name { get; private set; } = null!;
    public EmailAddress Email { get; private set; } = null!;
    public PhoneNumber Phone { get; private set; } = null!;
    public bool IsFavorite { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>Token de concorrência otimista (xmin do PostgreSQL), preenchido pelo EF.</summary>
    public uint Version { get; private set; }

    private Contact() { } // EF Core

    public static Contact Create(
        Guid userId, PersonName name, EmailAddress email, PhoneNumber phone, bool isFavorite, DateTime now)
    {
        if (userId == Guid.Empty)
            throw new DomainValidationException("userId", "O contato precisa pertencer a um usuário.");

        var contact = new Contact
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Name = name,
            Email = email,
            Phone = phone,
            IsFavorite = isFavorite,
            CreatedAt = now,
        };

        contact.Raise(new ContactCreated(
            contact.Id, userId, name.Value, email.Value, phone.Value, isFavorite, now));

        return contact;
    }

    public void Update(PersonName name, EmailAddress email, PhoneNumber phone, DateTime now)
    {
        if (Name == name && Email == email && Phone == phone)
            return;

        Name = name;
        Email = email;
        Phone = phone;
        UpdatedAt = now;

        Raise(new ContactUpdated(Id, UserId, name.Value, email.Value, phone.Value, now));
    }

    public void ToggleFavorite(DateTime now)
    {
        IsFavorite = !IsFavorite;
        UpdatedAt = now;

        Raise(new ContactFavoriteToggled(Id, UserId, IsFavorite, now));
    }

    /// <summary>Registra a exclusão; a remoção física fica a cargo do repositório.</summary>
    public void MarkAsDeleted(DateTime now) => Raise(new ContactDeleted(Id, UserId, now));

    public bool BelongsTo(Guid userId) => UserId == userId;
}

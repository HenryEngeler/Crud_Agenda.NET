using Agenda.Domain.Common;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;

namespace Agenda.Domain.Users;

public sealed class User : AggregateRoot
{
    public PersonName Name { get; private set; } = null!;
    public EmailAddress Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    private User() { } // EF Core

    public static User Create(PersonName name, EmailAddress email, string passwordHash, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainValidationException("password", "A senha é obrigatória.");

        return new User
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Email = email,
            PasswordHash = passwordHash,
            CreatedAt = now,
        };
    }
}

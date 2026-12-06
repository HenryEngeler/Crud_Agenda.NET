using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;

namespace Agenda.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken ct);

    Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken ct);

    void Add(User user);
}

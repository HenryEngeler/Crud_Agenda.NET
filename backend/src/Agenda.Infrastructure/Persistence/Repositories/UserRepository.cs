using Agenda.Application.Abstractions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AgendaDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken ct)
        => db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken ct)
        => db.Users.AnyAsync(u => u.Email == email, ct);

    public void Add(User user) => db.Users.Add(user);
}

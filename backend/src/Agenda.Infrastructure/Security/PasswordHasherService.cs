using Agenda.Application.Abstractions;
using Agenda.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Agenda.Infrastructure.Security;

/// <summary>PBKDF2 com salt aleatório via <see cref="PasswordHasher{TUser}"/> do ASP.NET Core Identity (regra U2).</summary>
public sealed class PasswordHasherService : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public bool Verify(string hash, string password)
        => _hasher.VerifyHashedPassword(null!, hash, password) is not PasswordVerificationResult.Failed;
}

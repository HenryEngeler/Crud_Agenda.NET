using Agenda.Application.Abstractions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Riok.Mapperly.Abstractions;

namespace Agenda.Application.Auth;

[Mapper]
public static partial class UserMapper
{
    [MapperIgnoreSource(nameof(User.PasswordHash))]
    [MapperIgnoreSource(nameof(User.CreatedAt))]
    [MapperIgnoreSource(nameof(User.DomainEvents))]
    public static partial UserDto ToDto(this User user);

    /// <summary>Emite o token e monta a resposta de autenticação.</summary>
    public static AuthResponse ToAuthResponse(this User user, ITokenService tokens)
    {
        var (accessToken, expiresAt) = tokens.Generate(user);
        return new AuthResponse(accessToken, expiresAt, user.ToDto());
    }

    private static string MapName(PersonName name) => name.Value;

    private static string MapEmail(EmailAddress email) => email.Value;
}

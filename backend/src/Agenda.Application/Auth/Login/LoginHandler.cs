using Agenda.Application.Abstractions;
using Agenda.Application.Common.Exceptions;
using Agenda.Domain.Exceptions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using MediatR;

namespace Agenda.Application.Auth.Login;

/// <summary>
/// Regra U4: e-mail malformado, inexistente ou senha errada produzem a mesma falha genérica,
/// e com custo parecido (um hash é calculado mesmo sem usuário), para não revelar quais e-mails têm conta.
/// </summary>
public sealed class LoginHandler(IUserRepository users, IPasswordHasher hasher, ITokenService tokens)
    : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken ct)
    {
        var password = request.Password ?? string.Empty;
        var user = await FindUserAsync(request.Email, ct);

        if (user is null)
        {
            hasher.Hash(password); // iguala o tempo de resposta ao caminho de senha errada
            throw new AuthenticationFailedException();
        }

        if (!hasher.Verify(user.PasswordHash, password))
            throw new AuthenticationFailedException();

        return user.ToAuthResponse(tokens);
    }

    private async Task<User?> FindUserAsync(string? rawEmail, CancellationToken ct)
    {
        try
        {
            return await users.GetByEmailAsync(EmailAddress.Create(rawEmail), ct);
        }
        catch (DomainValidationException)
        {
            return null;
        }
    }
}

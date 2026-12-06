using Agenda.Application.Abstractions;
using Agenda.Application.Common.Exceptions;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using MediatR;

namespace Agenda.Application.Auth.Login;

/// <summary>Regra U4: e-mail malformado, inexistente ou senha errada produzem a mesma falha genérica.</summary>
public sealed class LoginHandler(IUserRepository users, IPasswordHasher hasher, ITokenService tokens)
    : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken ct)
    {
        EmailAddress email;
        try
        {
            email = EmailAddress.Create(request.Email);
        }
        catch (DomainValidationException)
        {
            throw new AuthenticationFailedException();
        }

        var user = await users.GetByEmailAsync(email, ct);
        if (user is null || !hasher.Verify(user.PasswordHash, request.Password ?? string.Empty))
            throw new AuthenticationFailedException();

        return user.ToAuthResponse(tokens);
    }
}

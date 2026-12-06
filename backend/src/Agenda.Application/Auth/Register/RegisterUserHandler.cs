using Agenda.Application.Abstractions;
using Agenda.Domain.Exceptions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using MediatR;

namespace Agenda.Application.Auth.Register;

public sealed class RegisterUserHandler(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    ITokenService tokens,
    IDateTimeProvider clock) : IRequestHandler<RegisterUserCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RegisterUserCommand request, CancellationToken ct)
    {
        var name = PersonName.Create(request.Name);
        var email = EmailAddress.Create(request.Email);

        if (await users.EmailExistsAsync(email, ct))
            throw new ConflictException("Já existe uma conta com este e-mail.");

        var user = User.Create(name, email, hasher.Hash(request.Password!), clock.UtcNow);
        users.Add(user);
        await unitOfWork.SaveChangesAsync(ct);

        return user.ToAuthResponse(tokens);
    }
}

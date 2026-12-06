using MediatR;

namespace Agenda.Application.Auth.Register;

public sealed record RegisterUserCommand(string? Name, string? Email, string? Password) : IRequest<AuthResponse>;

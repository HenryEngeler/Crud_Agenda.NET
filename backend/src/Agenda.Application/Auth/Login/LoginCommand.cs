using MediatR;

namespace Agenda.Application.Auth.Login;

public sealed record LoginCommand(string? Email, string? Password) : IRequest<AuthResponse>;

namespace Agenda.Application.Auth;

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User);

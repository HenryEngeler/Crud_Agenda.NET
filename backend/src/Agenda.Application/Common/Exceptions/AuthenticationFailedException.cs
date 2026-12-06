namespace Agenda.Application.Common.Exceptions;

public sealed class AuthenticationFailedException(string message = "E-mail ou senha inválidos.") : Exception(message);

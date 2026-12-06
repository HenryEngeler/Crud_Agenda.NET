namespace Agenda.Domain.Exceptions;

/// <summary>Base para erros de regra de negócio; a API traduz cada subtipo em um status HTTP.</summary>
public abstract class DomainException(string message) : Exception(message);

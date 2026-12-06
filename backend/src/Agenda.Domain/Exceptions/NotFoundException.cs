namespace Agenda.Domain.Exceptions;

public sealed class NotFoundException(string resource, object key)
    : DomainException($"{resource} '{key}' não encontrado.");

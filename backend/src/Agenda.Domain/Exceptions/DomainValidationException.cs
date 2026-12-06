namespace Agenda.Domain.Exceptions;

/// <summary>Violação de invariante de um campo específico (vira 400 com erro por campo).</summary>
public sealed class DomainValidationException(string field, string message) : DomainException(message)
{
    public string Field { get; } = field;
}

namespace Agenda.Application.Common.Exceptions;

/// <summary>Falha de validação de entrada, com mensagens agrupadas por campo (camelCase).</summary>
public sealed class RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("Um ou mais campos são inválidos.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

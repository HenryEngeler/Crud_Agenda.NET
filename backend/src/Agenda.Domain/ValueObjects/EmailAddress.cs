using System.Text.RegularExpressions;
using Agenda.Domain.Exceptions;

namespace Agenda.Domain.ValueObjects;

/// <summary>E-mail normalizado (trim + minúsculas), máx. 150 caracteres.</summary>
public sealed partial record EmailAddress
{
    public const int MaxLength = 150;
    private const string Field = "email";

    public string Value { get; }

    private EmailAddress(string value) => Value = value;

    public static EmailAddress Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new DomainValidationException(Field, "O e-mail é obrigatório.");

        var normalized = raw.Trim().ToLowerInvariant();

        if (normalized.Length > MaxLength)
            throw new DomainValidationException(Field, $"O e-mail deve ter no máximo {MaxLength} caracteres.");

        if (!Format().IsMatch(normalized))
            throw new DomainValidationException(Field, "O e-mail informado é inválido.");

        return new EmailAddress(normalized);
    }

    public override string ToString() => Value;

    // Parte local: blocos alfanuméricos separados por ponto (sem ponto inicial/final/duplo).
    // Domínio: rótulos que não começam nem terminam com hífen, TLD só com letras (≥ 2).
    [GeneratedRegex(@"^[a-z0-9_%+\-]+(\.[a-z0-9_%+\-]+)*@([a-z0-9]([a-z0-9\-]*[a-z0-9])?\.)+[a-z]{2,}$")]
    private static partial Regex Format();
}

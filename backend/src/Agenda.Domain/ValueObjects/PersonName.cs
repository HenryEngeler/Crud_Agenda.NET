using System.Text;
using System.Text.RegularExpressions;
using Agenda.Domain.Exceptions;

namespace Agenda.Domain.ValueObjects;

/// <summary>Nome de pessoa: 3–100 caracteres, letras (com acento), espaço, apóstrofo e hífen.</summary>
public sealed partial record PersonName
{
    public const int MinLength = 3;
    public const int MaxLength = 100;
    private const string Field = "name";

    public string Value { get; }

    private PersonName(string value) => Value = value;

    public static PersonName Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new DomainValidationException(Field, "O nome é obrigatório.");

        // NFC junta acentos decompostos (e + ◌́ → é); apóstrofos tipográficos viram '.
        var normalized = Whitespace().Replace(raw.Normalize(NormalizationForm.FormC).Trim(), " ")
            .Replace('\u2019', '\'')
            .Replace('\u02BC', '\'');

        if (normalized.Length is < MinLength or > MaxLength)
            throw new DomainValidationException(Field, $"O nome deve ter entre {MinLength} e {MaxLength} caracteres.");

        if (!AllowedChars().IsMatch(normalized))
            throw new DomainValidationException(Field, "O nome deve conter apenas letras, espaços, apóstrofo ou hífen.");

        return new PersonName(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^\p{L}[\p{L} '\-]*$")]
    private static partial Regex AllowedChars();
}

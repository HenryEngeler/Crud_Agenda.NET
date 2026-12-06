using Agenda.Domain.Exceptions;

namespace Agenda.Domain.ValueObjects;

/// <summary>
/// Telefone brasileiro armazenado só com dígitos: 10 (fixo) ou 11 (celular).
/// DDD entre 11 e 99 sem terminar em 0; celular começa com 9 após o DDD.
/// Aceita DDI "55" colado na frente (12–13 dígitos).
/// </summary>
public sealed record PhoneNumber
{
    private const string Field = "phone";
    private const string CountryCode = "55";

    public string Value { get; }

    public string Formatted => Format(Value);

    private PhoneNumber(string value) => Value = value;

    public static PhoneNumber Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new DomainValidationException(Field, "O telefone é obrigatório.");

        var digits = new string(raw.Where(char.IsAsciiDigit).ToArray());

        if (digits.Length is 12 or 13 && digits.StartsWith(CountryCode, StringComparison.Ordinal))
            digits = digits[CountryCode.Length..];

        if (digits.Length is not (10 or 11))
            throw new DomainValidationException(Field, "O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular).");

        var ddd = int.Parse(digits[..2]);
        if (ddd < 11 || digits[1] == '0')
            throw new DomainValidationException(Field, "O DDD informado é inválido.");

        if (digits.Length == 11 && digits[2] != '9')
            throw new DomainValidationException(Field, "Celular deve começar com 9 após o DDD.");

        return new PhoneNumber(digits);
    }

    /// <summary>Formata dígitos já validados: (DD) NNNNN-NNNN ou (DD) NNNN-NNNN.</summary>
    public static string Format(string digits) => digits.Length switch
    {
        11 => $"({digits[..2]}) {digits[2..7]}-{digits[7..]}",
        10 => $"({digits[..2]}) {digits[2..6]}-{digits[6..]}",
        _ => digits,
    };

    public override string ToString() => Value;
}

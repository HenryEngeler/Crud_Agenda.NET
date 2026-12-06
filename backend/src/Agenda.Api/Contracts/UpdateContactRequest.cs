using System.ComponentModel.DataAnnotations;

namespace Agenda.Api.Contracts;

/// <summary>Novos dados do contato.</summary>
/// <remarks>
/// Propriedades (e não record posicional) para que os erros de validação usem o nome JSON (camelCase).
/// </remarks>
public sealed record UpdateContactRequest
{
    /// <summary>Nome (3–100 letras; acentos, espaço, apóstrofo e hífen).</summary>
    public string? Name { get; init; }

    /// <summary>E-mail (único na sua agenda).</summary>
    public string? Email { get; init; }

    /// <summary>Telefone brasileiro com DDD, com ou sem máscara (único na sua agenda).</summary>
    public string? Phone { get; init; }

    /// <summary>Valor de <c>version</c> lido no GET; se o contato mudou desde então, a resposta é 409.</summary>
    [Required(ErrorMessage = "A versão do contato é obrigatória.")]
    public uint? Version { get; init; }
}

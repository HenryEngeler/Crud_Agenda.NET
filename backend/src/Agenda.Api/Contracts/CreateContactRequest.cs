namespace Agenda.Api.Contracts;

/// <summary>Dados de um novo contato.</summary>
public sealed record CreateContactRequest
{
    /// <summary>Nome (3–100 letras; acentos, espaço, apóstrofo e hífen).</summary>
    public string? Name { get; init; }

    /// <summary>E-mail (único na sua agenda).</summary>
    public string? Email { get; init; }

    /// <summary>Telefone brasileiro com DDD, com ou sem máscara (único na sua agenda).</summary>
    public string? Phone { get; init; }

    /// <summary>Marca o contato como favorito.</summary>
    public bool IsFavorite { get; init; }
}

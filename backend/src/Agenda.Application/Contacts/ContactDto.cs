namespace Agenda.Application.Contacts;

/// <param name="Phone">Somente dígitos.</param>
/// <param name="PhoneFormatted">Telefone para exibição: (DD) NNNNN-NNNN.</param>
/// <param name="Version">Token de concorrência: devolvido pelo cliente ao editar.</param>
public sealed record ContactDto(
    Guid Id,
    string Name,
    string Email,
    string Phone,
    string PhoneFormatted,
    bool IsFavorite,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    uint Version);

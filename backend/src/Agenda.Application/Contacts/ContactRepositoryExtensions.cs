using Agenda.Application.Abstractions;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;

namespace Agenda.Application.Contacts;

public static class ContactRepositoryExtensions
{
    /// <summary>
    /// Carrega um contato do usuário. Contato de outro usuário é tratado como inexistente,
    /// para não revelar que o id existe (regra C1).
    /// </summary>
    public static async Task<Contact> GetOwnedAsync(
        this IContactRepository contacts, Guid contactId, Guid userId, CancellationToken ct)
    {
        var contact = await contacts.GetByIdAsync(contactId, ct);

        return contact is not null && contact.BelongsTo(userId)
            ? contact
            : throw new NotFoundException("Contato", contactId);
    }
}

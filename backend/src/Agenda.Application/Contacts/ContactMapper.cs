using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;
using Riok.Mapperly.Abstractions;

namespace Agenda.Application.Contacts;

/// <summary>Mapeamento gerado em tempo de compilação (Mapperly); campo esquecido vira erro de build.</summary>
[Mapper]
public static partial class ContactMapper
{
    [MapperIgnoreSource(nameof(Contact.UserId))]
    [MapperIgnoreSource(nameof(Contact.DomainEvents))]
    [MapProperty(nameof(@Contact.Phone.Formatted), nameof(ContactDto.PhoneFormatted))]
    public static partial ContactDto ToDto(this Contact contact);

    private static string MapName(PersonName name) => name.Value;

    private static string MapEmail(EmailAddress email) => email.Value;

    private static string MapPhone(PhoneNumber phone) => phone.Value;
}

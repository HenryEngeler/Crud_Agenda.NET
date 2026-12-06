using Agenda.Application.Contacts;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class ContactMapperTests
{
    private readonly ContactHandlerFixture _f = new();

    [Fact]
    public void ToDto_mapeia_todos_os_campos()
    {
        var contact = _f.SeedContact();

        var dto = contact.ToDto();

        dto.Id.ShouldBe(contact.Id);
        dto.Name.ShouldBe("Ana Maria");
        dto.Email.ShouldBe("ana@mail.com");
        dto.IsFavorite.ShouldBeFalse();
        dto.CreatedAt.ShouldBe(contact.CreatedAt);
        dto.UpdatedAt.ShouldBeNull();
        dto.Version.ShouldBe(contact.Version);
    }

    [Fact]
    public void ToDto_mapeia_telefone_formatado()
    {
        var dto = _f.SeedContact().ToDto();

        dto.Phone.ShouldBe("11912345678");
        dto.PhoneFormatted.ShouldBe("(11) 91234-5678");
    }
}

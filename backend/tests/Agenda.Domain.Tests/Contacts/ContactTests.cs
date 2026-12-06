using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using Shouldly;

namespace Agenda.Domain.Tests.Contacts;

public class ContactTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly PersonName Name = PersonName.Create("Ana Maria");
    private static readonly EmailAddress Email = EmailAddress.Create("ana@mail.com");
    private static readonly PhoneNumber Phone = PhoneNumber.Create("(11) 91234-5678");

    private static Contact NewContact() => Contact.Create(UserId, Name, Email, Phone, isFavorite: false, Now);

    [Fact]
    public void Create_preenche_campos_e_levanta_ContactCreated()
    {
        var c = NewContact();

        c.Id.ShouldNotBe(Guid.Empty);
        c.UserId.ShouldBe(UserId);
        c.CreatedAt.ShouldBe(Now);
        c.UpdatedAt.ShouldBeNull();
        var e = c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactCreated>();
        e.ContactId.ShouldBe(c.Id);
        e.UserId.ShouldBe(UserId);
        e.Phone.ShouldBe("11912345678");
        e.OccurredAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_rejeita_userId_vazio()
        => Should.Throw<DomainValidationException>(
            () => Contact.Create(Guid.Empty, Name, Email, Phone, false, Now)).Field.ShouldBe("userId");

    [Fact]
    public void Update_com_mudanca_atualiza_e_levanta_ContactUpdated()
    {
        var c = NewContact();
        c.ClearDomainEvents();

        c.Update(PersonName.Create("Outro Nome"), Email, Phone, Now.AddMinutes(1));

        c.Name.Value.ShouldBe("Outro Nome");
        c.UpdatedAt.ShouldBe(Now.AddMinutes(1));
        c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactUpdated>().Name.ShouldBe("Outro Nome");
    }

    [Fact]
    public void Update_sem_mudanca_nao_levanta_evento()
    {
        var c = NewContact();
        c.ClearDomainEvents();

        c.Update(PersonName.Create(" Ana  Maria "), EmailAddress.Create("ANA@mail.com"), PhoneNumber.Create("11912345678"), Now.AddMinutes(1));

        c.DomainEvents.ShouldBeEmpty();
        c.UpdatedAt.ShouldBeNull();
    }

    [Fact]
    public void ToggleFavorite_inverte_e_levanta_evento()
    {
        var c = NewContact();
        c.ClearDomainEvents();

        c.ToggleFavorite(Now);

        c.IsFavorite.ShouldBeTrue();
        c.UpdatedAt.ShouldBe(Now);
        c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactFavoriteToggled>().IsFavorite.ShouldBeTrue();
    }

    [Fact]
    public void MarkAsDeleted_levanta_ContactDeleted()
    {
        var c = NewContact();
        c.ClearDomainEvents();

        c.MarkAsDeleted(Now);

        c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactDeleted>().ContactId.ShouldBe(c.Id);
    }

    [Fact]
    public void BelongsTo_compara_dono()
    {
        var c = NewContact();
        c.BelongsTo(UserId).ShouldBeTrue();
        c.BelongsTo(Guid.NewGuid()).ShouldBeFalse();
    }
}

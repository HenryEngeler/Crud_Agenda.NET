using Agenda.Application.Abstractions;
using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;
using NSubstitute;

namespace Agenda.Application.Tests.Contacts;

/// <summary>Dublês compartilhados pelos testes de handlers de contato.</summary>
public sealed class ContactHandlerFixture
{
    public static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    public Guid UserId { get; } = Guid.NewGuid();
    public IContactRepository Repo { get; } = Substitute.For<IContactRepository>();
    public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
    public IEventPublisher Publisher { get; } = Substitute.For<IEventPublisher>();
    public ICurrentUser CurrentUser { get; } = Substitute.For<ICurrentUser>();
    public IDateTimeProvider Clock { get; } = Substitute.For<IDateTimeProvider>();

    public ContactHandlerFixture()
    {
        CurrentUser.UserId.Returns(UserId);
        Clock.UtcNow.Returns(Now);
    }

    /// <summary>Cria um contato (por padrão do usuário atual), limpa os eventos e o expõe no repositório.</summary>
    public Contact SeedContact(Guid? userId = null, string email = "ana@mail.com", string phone = "11912345678")
    {
        var contact = Contact.Create(
            userId ?? UserId,
            PersonName.Create("Ana Maria"),
            EmailAddress.Create(email),
            PhoneNumber.Create(phone),
            isFavorite: false,
            Now.AddDays(-1));
        contact.ClearDomainEvents();
        Repo.GetByIdAsync(contact.Id, Arg.Any<CancellationToken>()).Returns(contact);
        return contact;
    }
}

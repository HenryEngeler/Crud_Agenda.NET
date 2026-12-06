using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;

namespace Agenda.Infrastructure.Tests.Persistence;

internal static class TestData
{
    public static Contact NewContact(Guid userId, string name = "Ana Maria", string email = "ana@mail.com",
        string phone = "11912345678", bool favorite = false, DateTime? createdAt = null)
        => Contact.Create(userId, PersonName.Create(name), EmailAddress.Create(email), PhoneNumber.Create(phone),
            favorite, createdAt ?? PostgresFixture.Now);
}

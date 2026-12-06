using Agenda.Domain.Exceptions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Shouldly;

namespace Agenda.Domain.Tests.Users;

public class UserTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_preenche_campos()
    {
        var user = User.Create(PersonName.Create("Ana Maria"), EmailAddress.Create(" Ana@Mail.com "), "hash", Now);

        user.Id.ShouldNotBe(Guid.Empty);
        user.Email.Value.ShouldBe("ana@mail.com");
        user.PasswordHash.ShouldBe("hash");
        user.CreatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_rejeita_hash_vazio(string hash)
        => Should.Throw<DomainValidationException>(
            () => User.Create(PersonName.Create("Ana Maria"), EmailAddress.Create("ana@mail.com"), hash, Now))
            .Field.ShouldBe("password");
}

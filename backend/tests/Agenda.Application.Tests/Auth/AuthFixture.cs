using Agenda.Application.Abstractions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using NSubstitute;

namespace Agenda.Application.Tests.Auth;

public sealed class AuthFixture
{
    public static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    public IUserRepository Users { get; } = Substitute.For<IUserRepository>();
    public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
    public IPasswordHasher Hasher { get; } = Substitute.For<IPasswordHasher>();
    public ITokenService Tokens { get; } = Substitute.For<ITokenService>();
    public IDateTimeProvider Clock { get; } = Substitute.For<IDateTimeProvider>();

    public AuthFixture()
    {
        Clock.UtcNow.Returns(Now);
        Hasher.Hash("Senha123").Returns("HASH");
        Tokens.Generate(Arg.Any<User>()).Returns(("jwt", Now.AddHours(1)));
    }

    public User SeedUser()
    {
        var user = User.Create(PersonName.Create("Ana Maria"), EmailAddress.Create("ana@mail.com"), "HASH", Now);
        Users.GetByEmailAsync(EmailAddress.Create("ana@mail.com"), Arg.Any<CancellationToken>()).Returns(user);
        Hasher.Verify("HASH", "Senha123").Returns(true);
        return user;
    }
}

using Agenda.Domain.ValueObjects;
using Agenda.Infrastructure.Persistence.Repositories;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public class UserRepositoryTests(PostgresFixture fx)
{
    [Fact]
    public async Task GetByEmail_encontra_usuario()
    {
        var user = await fx.CreateUserAsync();

        await using var db = fx.CreateContext();
        var loaded = await new UserRepository(db).GetByEmailAsync(user.Email, default);

        loaded.ShouldNotBeNull().Id.ShouldBe(user.Id);
    }

    [Fact]
    public async Task EmailExists()
    {
        var user = await fx.CreateUserAsync();

        await using var db = fx.CreateContext();
        var repo = new UserRepository(db);

        (await repo.EmailExistsAsync(user.Email, default)).ShouldBeTrue();
        (await repo.EmailExistsAsync(EmailAddress.Create($"nao-{Guid.NewGuid():N}@mail.com"), default)).ShouldBeFalse();
    }
}

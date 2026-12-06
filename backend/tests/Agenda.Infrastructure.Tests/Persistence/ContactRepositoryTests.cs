using Agenda.Domain.ValueObjects;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Persistence.Repositories;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public class ContactRepositoryTests(PostgresFixture fx)
{
    private async Task<Guid> SeedAsync(Guid userId, string email = "ana@mail.com", string phone = "11912345678")
    {
        var contact = TestData.NewContact(userId, email: email, phone: phone);
        await using var db = fx.CreateContext();
        var repo = new ContactRepository(db);
        repo.Add(contact);
        await new UnitOfWork(db).SaveChangesAsync(CancellationToken.None);
        return contact.Id;
    }

    [Fact]
    public async Task Add_e_GetById()
    {
        var user = await fx.CreateUserAsync();
        var id = await SeedAsync(user.Id);

        await using var db = fx.CreateContext();
        var loaded = await new ContactRepository(db).GetByIdAsync(id, CancellationToken.None);

        loaded.ShouldNotBeNull().UserId.ShouldBe(user.Id);
    }

    [Fact]
    public async Task EmailInUse_considera_so_o_mesmo_usuario()
    {
        var owner = await fx.CreateUserAsync();
        var other = await fx.CreateUserAsync();
        await SeedAsync(owner.Id);

        await using var db = fx.CreateContext();
        var repo = new ContactRepository(db);

        (await repo.EmailInUseAsync(owner.Id, EmailAddress.Create("ana@mail.com"), null, default)).ShouldBeTrue();
        (await repo.EmailInUseAsync(other.Id, EmailAddress.Create("ana@mail.com"), null, default)).ShouldBeFalse();
    }

    [Fact]
    public async Task EmailInUse_ignora_o_proprio_contato()
    {
        var user = await fx.CreateUserAsync();
        var id = await SeedAsync(user.Id);

        await using var db = fx.CreateContext();
        (await new ContactRepository(db).EmailInUseAsync(user.Id, EmailAddress.Create("ana@mail.com"), id, default))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task PhoneInUse_detecta_duplicado()
    {
        var user = await fx.CreateUserAsync();
        var id = await SeedAsync(user.Id);

        await using var db = fx.CreateContext();
        var repo = new ContactRepository(db);

        (await repo.PhoneInUseAsync(user.Id, PhoneNumber.Create("(11) 91234-5678"), null, default)).ShouldBeTrue();
        (await repo.PhoneInUseAsync(user.Id, PhoneNumber.Create("(11) 91234-5678"), id, default)).ShouldBeFalse();
    }

    [Fact]
    public async Task Remove_apaga()
    {
        var user = await fx.CreateUserAsync();
        var id = await SeedAsync(user.Id);

        await using (var db = fx.CreateContext())
        {
            var repo = new ContactRepository(db);
            repo.Remove((await repo.GetByIdAsync(id, default))!);
            await new UnitOfWork(db).SaveChangesAsync(default);
        }

        await using var check = fx.CreateContext();
        (await new ContactRepository(check).GetByIdAsync(id, default)).ShouldBeNull();
    }
}

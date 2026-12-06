using Agenda.Domain.Exceptions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Agenda.Infrastructure.Persistence;
using Agenda.Infrastructure.Persistence.Repositories;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public class UnitOfWorkTests(PostgresFixture fx)
{
    private const string ConcurrencyMessage = "O contato foi alterado por outra operação. Recarregue e tente novamente.";

    [Fact]
    public async Task Email_duplicado_no_indice_vira_Conflict_com_mensagem_do_campo()
    {
        var user = await fx.CreateUserAsync();
        await using var db = fx.CreateContext();
        db.Contacts.Add(TestData.NewContact(user.Id, email: "dup@mail.com", phone: "11911111111"));
        db.Contacts.Add(TestData.NewContact(user.Id, email: "dup@mail.com", phone: "11922222222"));

        var ex = await Should.ThrowAsync<ConflictException>(() => new UnitOfWork(db).SaveChangesAsync(default));

        ex.Message.ShouldBe("Você já possui um contato com este e-mail.");
    }

    [Fact]
    public async Task Telefone_duplicado_no_indice_vira_Conflict_com_mensagem_do_campo()
    {
        var user = await fx.CreateUserAsync();
        await using var db = fx.CreateContext();
        db.Contacts.Add(TestData.NewContact(user.Id, email: "a@mail.com", phone: "11933333333"));
        db.Contacts.Add(TestData.NewContact(user.Id, email: "b@mail.com", phone: "11933333333"));

        var ex = await Should.ThrowAsync<ConflictException>(() => new UnitOfWork(db).SaveChangesAsync(default));

        ex.Message.ShouldBe("Você já possui um contato com este telefone.");
    }

    [Fact]
    public async Task Usuario_com_email_duplicado_vira_Conflict()
    {
        var existing = await fx.CreateUserAsync();
        await using var db = fx.CreateContext();
        db.Users.Add(User.Create(PersonName.Create("Outra Pessoa"), existing.Email, "HASH", PostgresFixture.Now));

        var ex = await Should.ThrowAsync<ConflictException>(() => new UnitOfWork(db).SaveChangesAsync(default));

        ex.Message.ShouldBe("Já existe uma conta com este e-mail.");
    }

    [Fact]
    public async Task Edicoes_concorrentes_viram_Conflict()
    {
        var user = await fx.CreateUserAsync();
        var contact = TestData.NewContact(user.Id);
        await using (var seed = fx.CreateContext())
        {
            seed.Contacts.Add(contact);
            await seed.SaveChangesAsync();
        }

        await using var first = fx.CreateContext();
        await using var second = fx.CreateContext();
        var a = (await new ContactRepository(first).GetByIdAsync(contact.Id, default))!;
        var b = (await new ContactRepository(second).GetByIdAsync(contact.Id, default))!;

        a.ToggleFavorite(PostgresFixture.Now);
        await new UnitOfWork(first).SaveChangesAsync(default);

        b.Update(PersonName.Create("Nome Novo"), b.Email, b.Phone, PostgresFixture.Now);
        var ex = await Should.ThrowAsync<ConflictException>(() => new UnitOfWork(second).SaveChangesAsync(default));

        ex.Message.ShouldBe(ConcurrencyMessage);
    }

    [Fact]
    public async Task Versao_esperada_antiga_vira_Conflict()
    {
        var user = await fx.CreateUserAsync();
        var contact = TestData.NewContact(user.Id);
        await using (var seed = fx.CreateContext())
        {
            seed.Contacts.Add(contact);
            await seed.SaveChangesAsync();
        }

        await using var db = fx.CreateContext();
        var repo = new ContactRepository(db);
        var loaded = (await repo.GetByIdAsync(contact.Id, default))!;
        repo.SetExpectedVersion(loaded, loaded.Version - 1);
        loaded.Update(PersonName.Create("Nome Novo"), loaded.Email, loaded.Phone, PostgresFixture.Now);

        var ex = await Should.ThrowAsync<ConflictException>(() => new UnitOfWork(db).SaveChangesAsync(default));

        ex.Message.ShouldBe(ConcurrencyMessage);
    }
}

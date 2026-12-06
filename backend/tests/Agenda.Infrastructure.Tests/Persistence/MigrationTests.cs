using Agenda.Domain.Contacts;
using Agenda.Domain.ValueObjects;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Persistence;

[Collection(PostgresCollection.Name)]
public class MigrationTests(PostgresFixture fx)
{
    [Fact]
    public async Task Migrations_criam_tabelas_e_indices_unicos()
    {
        await using var conn = await fx.DataSource.OpenConnectionAsync();

        var tables = (await conn.QueryAsync<string>(
            "SELECT tablename FROM pg_tables WHERE schemaname = 'public'")).ToList();
        tables.ShouldContain("users");
        tables.ShouldContain("contacts");
        tables.ShouldContain("contact_audit_logs");

        var uniqueIndexes = (await conn.QueryAsync<string>(
            "SELECT indexname FROM pg_indexes WHERE schemaname = 'public' AND indexdef LIKE 'CREATE UNIQUE%'")).ToList();
        uniqueIndexes.ShouldContain("ix_contacts_user_id_email");
        uniqueIndexes.ShouldContain("ix_contacts_user_id_phone");
        uniqueIndexes.ShouldContain("ix_users_email");
    }

    [Fact]
    public async Task Contato_faz_round_trip_com_value_objects_UTC_e_versao()
    {
        var user = await fx.CreateUserAsync();
        var contact = Contact.Create(user.Id, PersonName.Create("José D'Ávila"), EmailAddress.Create("jose@mail.com"),
            PhoneNumber.Create("(11) 91234-5678"), isFavorite: true, PostgresFixture.Now);

        await using (var db = fx.CreateContext())
        {
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();
        }

        await using var read = fx.CreateContext();
        var loaded = await read.Contacts.SingleAsync(c => c.Id == contact.Id);

        loaded.Name.Value.ShouldBe("José D'Ávila");
        loaded.Email.Value.ShouldBe("jose@mail.com");
        loaded.Phone.Value.ShouldBe("11912345678");
        loaded.IsFavorite.ShouldBeTrue();
        loaded.CreatedAt.ShouldBe(PostgresFixture.Now);
        loaded.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        loaded.Version.ShouldBeGreaterThan(0u);
    }
}

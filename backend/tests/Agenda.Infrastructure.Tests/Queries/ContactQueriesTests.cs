using Agenda.Application.Contacts.Queries;
using Agenda.Domain.Contacts;
using Agenda.Infrastructure.Persistence.Audit;
using Agenda.Infrastructure.Queries;
using Agenda.Infrastructure.Tests.Persistence;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Queries;

[Collection(PostgresCollection.Name)]
public class ContactQueriesTests(PostgresFixture fx)
{
    private ContactQueries Queries() => new(fx.DataSource);

    private async Task<Guid> UserWithContactsAsync(params Contact[] contacts)
    {
        var user = await fx.CreateUserAsync();
        await using var db = fx.CreateContext();
        foreach (var c in contacts)
            db.Contacts.Add(TestData.NewContact(user.Id, c.Name.Value, c.Email.Value, c.Phone.Value, c.IsFavorite, c.CreatedAt));
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static Contact C(string name, string email, string phone, bool fav = false, int day = 1)
        => TestData.NewContact(Guid.NewGuid(), name, email, phone, fav, new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc));

    private static readonly Contact[] ThreeContacts =
    [
        C("Caio Lima", "caio@mail.com", "11933333333", day: 3),
        C("Ana Souza", "ana@mail.com", "11912345678", day: 1),
        C("Bia Rocha", "bia@empresa.com", "2133334444", fav: true, day: 2),
    ];

    [Fact]
    public async Task Lista_so_contatos_do_usuario()
    {
        var userId = await UserWithContactsAsync(ThreeContacts);
        await UserWithContactsAsync(C("Outro Dono", "x@mail.com", "11988887777"));

        var page = await Queries().ListAsync(userId, new GetContactsQuery(), default);

        page.TotalCount.ShouldBe(3);
        page.Items.ShouldAllBe(c => c.Name != "Outro Dono");
    }

    [Fact]
    public async Task Favoritos_vem_primeiro_depois_ordenacao()
    {
        var userId = await UserWithContactsAsync(ThreeContacts);

        var page = await Queries().ListAsync(userId, new GetContactsQuery(), default);

        page.Items.Select(c => c.Name).ShouldBe(["Bia Rocha", "Ana Souza", "Caio Lima"]);
    }

    [Fact]
    public async Task Ordena_por_email_desc()
    {
        var userId = await UserWithContactsAsync(ThreeContacts);

        var page = await Queries().ListAsync(userId, new GetContactsQuery(SortBy: "EMAIL", Descending: true), default);

        page.Items.Select(c => c.Email).ShouldBe(["bia@empresa.com", "caio@mail.com", "ana@mail.com"]);
    }

    [Fact]
    public async Task Paginacao_retorna_total_e_pagina()
    {
        var many = Enumerable.Range(1, 12)
            .Select(i => C($"Pessoa {(char)('A' + i)}", $"p{i}@mail.com", $"119{i:D8}"))
            .ToArray();
        var userId = await UserWithContactsAsync(many);

        var page = await Queries().ListAsync(userId, new GetContactsQuery(Page: 2, PageSize: 5), default);

        page.Items.Count.ShouldBe(5);
        page.TotalCount.ShouldBe(12);
        page.TotalPages.ShouldBe(3);
        page.Items[0].Name.ShouldBe("Pessoa G");
    }

    [Theory]
    [InlineData("ana", "Ana Souza")]
    [InlineData("EMPRESA.COM", "Bia Rocha")]
    [InlineData("91234", "Ana Souza")]
    [InlineData("(11) 9123", "Ana Souza")]
    public async Task Busca_por_nome_email_e_digitos_do_telefone(string term, string expected)
    {
        var userId = await UserWithContactsAsync(ThreeContacts);

        var page = await Queries().ListAsync(userId, new GetContactsQuery(Search: term), default);

        page.Items.Select(c => c.Name).ShouldBe([expected]);
    }

    [Theory]
    [InlineData("zz")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Busca_sem_digitos_e_com_curingas_nao_casa_tudo(string term)
    {
        var userId = await UserWithContactsAsync(ThreeContacts);

        var page = await Queries().ListAsync(userId, new GetContactsQuery(Search: term), default);

        page.TotalCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("ana2@mail.com")]          // e-mail com dígito não pode virar busca por telefone
    [InlineData("+55 (11) 91234-5678")]    // telefone colado com DDI
    public async Task Busca_por_telefone_so_quando_o_termo_parece_telefone(string term)
    {
        var userId = await UserWithContactsAsync(
            C("Ana Souza", "ana2@mail.com", "11912345678"),
            C("Bia Rocha", "bia@mail.com", "2122223333"),
            C("Caio Lima", "caio@mail.com", "11922224444"));

        var page = await Queries().ListAsync(userId, new GetContactsQuery(Search: term), default);

        page.Items.Select(c => c.Name).ShouldBe(["Ana Souza"]);
    }

    [Fact]
    public async Task GetById_de_outro_usuario_retorna_null()
    {
        var owner = await fx.CreateUserAsync();
        var contact = TestData.NewContact(owner.Id);
        await using (var db = fx.CreateContext()) { db.Contacts.Add(contact); await db.SaveChangesAsync(); }
        var stranger = await fx.CreateUserAsync();

        (await Queries().GetByIdAsync(stranger.Id, contact.Id, default)).ShouldBeNull();
    }

    [Fact]
    public async Task GetById_preenche_telefone_formatado_e_versao()
    {
        var owner = await fx.CreateUserAsync();
        var contact = TestData.NewContact(owner.Id);
        await using (var db = fx.CreateContext()) { db.Contacts.Add(contact); await db.SaveChangesAsync(); }

        var dto = (await Queries().GetByIdAsync(owner.Id, contact.Id, default)).ShouldNotBeNull();

        dto.PhoneFormatted.ShouldBe("(11) 91234-5678");
        dto.Version.ShouldBe(contact.Version);
        dto.Version.ShouldBeGreaterThan(0u);
        dto.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Historico_filtra_por_usuario_e_ordena_por_data()
    {
        var owner = await fx.CreateUserAsync();
        var stranger = await fx.CreateUserAsync();
        var contactId = Guid.NewGuid();
        await using (var db = fx.CreateContext())
        {
            db.ContactAuditLogs.AddRange(
                Log(owner.Id, contactId, "Updated", 2),
                Log(owner.Id, contactId, "Created", 1),
                Log(stranger.Id, contactId, "Deleted", 3));
            await db.SaveChangesAsync();
        }

        var history = await Queries().GetHistoryAsync(owner.Id, contactId, default);

        history.Select(h => h.Action).ShouldBe(["Created", "Updated"]);
        history[0].Payload.ShouldContain("\"x\"");
    }

    private static ContactAuditLog Log(Guid userId, Guid contactId, string action, int minute) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        ContactId = contactId,
        Action = action,
        Payload = """{"x": 1}""",
        OccurredAt = PostgresFixture.Now.AddMinutes(minute),
    };
}

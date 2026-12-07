using System.Text;
using Agenda.Infrastructure.Messaging;
using Dapper;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Messaging;

[Collection(MessagingCollection.Name)]
public class ContactAuditWriterTests(MessagingFixture fx)
{
    private static byte[] Body(Guid contactId, Guid userId, string occurredAt = "2026-12-06T12:00:00Z")
        => Encoding.UTF8.GetBytes(
            $$"""{"contactId":"{{contactId}}","userId":"{{userId}}","name":"Ana Souza","occurredAt":"{{occurredAt}}"}""");

    private async Task<bool> WriteAsync(string? messageId, string? action, byte[] body)
    {
        await using var db = fx.CreateContext();
        return await new ContactAuditWriter(db).WriteAsync(messageId, action, body, CancellationToken.None);
    }

    [Fact]
    public async Task Grava_linha_com_campos_do_evento()
    {
        var (messageId, contactId, userId) = (Guid.CreateVersion7(), Guid.NewGuid(), Guid.NewGuid());

        (await WriteAsync(messageId.ToString(), "Created", Body(contactId, userId, "2026-12-06T09:00:00-03:00"))).ShouldBeTrue();

        await using var conn = await fx.DataSource.OpenConnectionAsync();
        var row = await conn.QuerySingleAsync<(Guid ContactId, Guid UserId, string Action, string Payload, DateTime OccurredAt)>(
            "SELECT contact_id, user_id, action, payload::text, occurred_at FROM contact_audit_logs WHERE id = @messageId",
            new { messageId });
        row.ContactId.ShouldBe(contactId);
        row.UserId.ShouldBe(userId);
        row.Action.ShouldBe("Created");
        row.Payload.ShouldContain("\"name\": \"Ana Souza\"");
        row.OccurredAt.ShouldBe(new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc));
        row.OccurredAt.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Mesma_mensagem_duas_vezes_grava_uma_linha()
    {
        var messageId = Guid.CreateVersion7();
        var body = Body(Guid.NewGuid(), Guid.NewGuid());

        (await WriteAsync(messageId.ToString(), "Updated", body)).ShouldBeTrue();
        (await WriteAsync(messageId.ToString(), "Updated", body)).ShouldBeFalse();

        await using var conn = await fx.DataSource.OpenConnectionAsync();
        (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM contact_audit_logs WHERE id = @messageId", new { messageId }))
            .ShouldBe(1);
    }

    [Theory]
    [InlineData("valid", "Created", "nao é json")]
    [InlineData("abc", "Created", "ok")]
    [InlineData(null, "Created", "ok")]
    [InlineData("valid", "Hacked", "ok")]
    [InlineData("valid", null, "ok")]
    [InlineData("valid", "Created", "{}")]
    [InlineData("valid", "Created", "[]")]
    [InlineData("valid", "Created", "sem-data")]
    public async Task Mensagem_invalida_lanca(string? messageId, string? action, string bodyKind)
    {
        var id = messageId == "valid" ? Guid.CreateVersion7().ToString() : messageId;
        var body = bodyKind switch
        {
            "ok" => Body(Guid.NewGuid(), Guid.NewGuid()),
            "sem-data" => Encoding.UTF8.GetBytes($$"""{"contactId":"{{Guid.NewGuid()}}","userId":"{{Guid.NewGuid()}}"}"""),
            _ => Encoding.UTF8.GetBytes(bodyKind),
        };

        await Should.ThrowAsync<InvalidAuditMessageException>(() => WriteAsync(id, action, body));
    }

    [Fact]
    public async Task Payload_que_o_banco_rejeita_para_sempre_e_invalido()
    {
        var body = Encoding.UTF8.GetBytes(
            $$"""{"contactId":"{{Guid.NewGuid()}}","userId":"{{Guid.NewGuid()}}","name":"A\u0000B","occurredAt":"2026-12-06T12:00:00Z"}""");

        await Should.ThrowAsync<InvalidAuditMessageException>(() => WriteAsync(Guid.CreateVersion7().ToString(), "Created", body));
    }
}

using System.Text;
using System.Text.Json;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agenda.Infrastructure.Messaging;

/// <summary>Mensagem que nunca poderá ser processada (vai para a dead-letter queue, sem nova tentativa).</summary>
public sealed class InvalidAuditMessageException(string reason) : Exception(reason);

/// <summary>
/// Grava uma mensagem de evento de contato no histórico (regra C10).
/// Idempotente: o MessageId vira a chave primária e reentregas são ignoradas (ON CONFLICT DO NOTHING).
/// </summary>
public sealed class ContactAuditWriter(AgendaDbContext db)
{
    /// <returns><c>true</c> se gravou; <c>false</c> se a mensagem já tinha sido gravada.</returns>
    public async Task<bool> WriteAsync(string? messageId, string? action, ReadOnlyMemory<byte> body, CancellationToken ct)
    {
        if (!Guid.TryParse(messageId, out var id))
            throw new InvalidAuditMessageException($"MessageId inválido: '{messageId}'.");

        if (action is null || !ContactEventRoutes.Actions.Contains(action))
            throw new InvalidAuditMessageException($"Ação desconhecida: '{action}'.");

        var (contactId, userId, occurredAt, payload) = Parse(body);

        try
        {
            var inserted = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO contact_audit_logs (id, contact_id, user_id, action, payload, occurred_at)
                VALUES ({id}, {contactId}, {userId}, {action}, CAST({payload} AS jsonb), {occurredAt})
                ON CONFLICT (id) DO NOTHING
                """, ct);

            return inserted == 1;
        }
        catch (PostgresException ex) when (IsPermanentDataError(ex.SqlState))
        {
            // Classe 22 (dado inválido, ex.: \u0000 no jsonb) e 23 (restrição): repetir nunca vai funcionar.
            throw new InvalidAuditMessageException($"Rejeitada pelo banco ({ex.SqlState}): {ex.MessageText}");
        }
    }

    private static bool IsPermanentDataError(string sqlState)
        => sqlState.StartsWith("22", StringComparison.Ordinal) || sqlState.StartsWith("23", StringComparison.Ordinal);

    private static (Guid ContactId, Guid UserId, DateTime OccurredAt, string Payload) Parse(ReadOnlyMemory<byte> body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidAuditMessageException("O corpo deve ser um objeto JSON.");

            return (
                RequiredGuid(root, "contactId"),
                RequiredGuid(root, "userId"),
                root.TryGetProperty("occurredAt", out var at) && at.TryGetDateTimeOffset(out var when)
                    ? when.UtcDateTime
                    : throw new InvalidAuditMessageException("Campo 'occurredAt' ausente ou inválido."),
                Encoding.UTF8.GetString(body.Span));
        }
        catch (JsonException ex)
        {
            throw new InvalidAuditMessageException($"JSON inválido: {ex.Message}");
        }
    }

    private static Guid RequiredGuid(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.TryGetGuid(out var guid)
            ? guid
            : throw new InvalidAuditMessageException($"Campo '{name}' ausente ou inválido.");
}

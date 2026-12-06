namespace Agenda.Infrastructure.Persistence.Audit;

/// <summary>Registro de auditoria gravado pelo Worker a partir dos eventos do RabbitMQ (regra C10).</summary>
public sealed class ContactAuditLog
{
    public Guid Id { get; set; }
    public Guid ContactId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Created, Updated, FavoriteToggled ou Deleted.</summary>
    public string Action { get; set; } = null!;

    /// <summary>Evento serializado (jsonb).</summary>
    public string Payload { get; set; } = null!;

    public DateTime OccurredAt { get; set; }
}

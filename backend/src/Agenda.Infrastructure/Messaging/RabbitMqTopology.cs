using RabbitMQ.Client;

namespace Agenda.Infrastructure.Messaging;

/// <summary>
/// Exchange topic de contatos → fila de auditoria (com dead-letter) → DLQ.
/// Declaração idempotente: API e Worker declaram na conexão, sem depender da ordem de subida.
/// </summary>
public static class RabbitMqTopology
{
    public const string Exchange = "agenda.contacts";
    public const string AuditQueue = "agenda.contacts.audit";
    public const string AuditBinding = "contact.*";
    public const string DeadLetterExchange = "agenda.contacts.dlx";
    public const string DeadLetterQueue = "agenda.contacts.audit.dlq";

    public static async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: ct);

        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, routingKey: string.Empty, cancellationToken: ct);

        await channel.QueueDeclareAsync(AuditQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = DeadLetterExchange },
            cancellationToken: ct);
        await channel.QueueBindAsync(AuditQueue, Exchange, AuditBinding, cancellationToken: ct);
    }
}

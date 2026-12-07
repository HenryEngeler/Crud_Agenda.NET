using System.Text.Json;
using Agenda.Application.Abstractions;
using Agenda.Domain.Common;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Agenda.Infrastructure.Messaging;

/// <summary>
/// Publica eventos de contato no exchange topic com confirmação do broker.
/// Nunca lança: o dado já foi gravado, então uma falha aqui é logada e não derruba a request.
/// Toda a publicação tem um teto de tempo (<see cref="RabbitMqOptions.PublishTimeoutSeconds"/>), inclusive
/// a espera pela conexão e pela confirmação do broker (ex.: broker travado por alarme de disco/memória).
/// </summary>
public sealed class RabbitMqEventPublisher(
    RabbitMqConnection connection,
    ILogger<RabbitMqEventPublisher> logger,
    IDateTimeProvider clock) : IEventPublisher
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly CreateChannelOptions ConfirmedChannel =
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

    public async Task PublishAsync(IReadOnlyCollection<IDomainEvent> events, CancellationToken ct)
    {
        if (events.Count == 0)
            return;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(connection.Settings.PublishTimeoutSeconds));
        ct = timeout.Token;

        try
        {
            var conn = await connection.GetAsync(ct);
            await using var channel = await conn.CreateChannelAsync(ConfirmedChannel, ct);
            await RabbitMqTopology.DeclareAsync(channel, ct);

            foreach (var domainEvent in events)
            {
                var (routingKey, action) = ContactEventRoutes.For(domainEvent);
                var properties = new BasicProperties
                {
                    MessageId = Guid.CreateVersion7().ToString(),
                    Type = action,
                    ContentType = "application/json",
                    DeliveryMode = DeliveryModes.Persistent,
                    Timestamp = new AmqpTimestamp(new DateTimeOffset(clock.UtcNow).ToUnixTimeSeconds()),
                };
                var body = JsonSerializer.SerializeToUtf8Bytes(domainEvent, domainEvent.GetType(), Json);

                await channel.BasicPublishAsync(RabbitMqTopology.Exchange, routingKey, mandatory: false, properties, body, ct);
            }
        }
        catch (BrokerUnavailableException ex)
        {
            logger.LogWarning("{Count} evento(s) não publicado(s): {Reason}", events.Count, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao publicar {Count} evento(s) no RabbitMQ", events.Count);
        }
    }
}

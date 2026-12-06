using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Agenda.Infrastructure.Messaging;

/// <summary>
/// Consome a fila de auditoria e grava o histórico. Ack manual:
/// sucesso → ack; mensagem inválida → nack sem requeue (vai para a DLQ);
/// falha transitória (ex.: banco fora) → espera e devolve para a fila.
/// Se o broker não estiver disponível, tenta reconectar até o serviço ser parado.
/// </summary>
public sealed class AuditConsumerService(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<AuditConsumerService> logger) : BackgroundService
{
    private const ushort Prefetch = 10;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "RabbitMQ indisponível; nova tentativa em {Delay}s", ReconnectDelay.TotalSeconds);
                await CloseChannelAsync();
                try
                {
                    await Task.Delay(ReconnectDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await CloseChannelAsync();
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var conn = await connection.GetAsync(stoppingToken);
        var channel = await conn.CreateChannelAsync(cancellationToken: stoppingToken);
        _channel = channel;

        await RabbitMqTopology.DeclareAsync(channel, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: Prefetch, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
        await channel.BasicConsumeAsync(RabbitMqTopology.AuditQueue, autoAck: false, consumer, stoppingToken);

        logger.LogInformation("Consumindo a fila {Queue}", RabbitMqTopology.AuditQueue);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var messageId = delivery.BasicProperties.MessageId;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var writer = scope.ServiceProvider.GetRequiredService<ContactAuditWriter>();
            var written = await writer.WriteAsync(messageId, delivery.BasicProperties.Type, delivery.Body, stoppingToken);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
            logger.LogInformation(written ? "Auditoria gravada: {MessageId}" : "Mensagem repetida ignorada: {MessageId}", messageId);
        }
        catch (InvalidAuditMessageException ex)
        {
            logger.LogWarning("Mensagem {MessageId} inválida, enviada para a DLQ: {Reason}", messageId, ex.Message);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao gravar a mensagem {MessageId}; devolvendo para a fila", messageId);
            if (!stoppingToken.IsCancellationRequested)
                await Task.Delay(RetryDelay, CancellationToken.None);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
        }
    }

    private async Task CloseChannelAsync()
    {
        if (_channel is null)
            return;

        try
        {
            await _channel.DisposeAsync();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Erro ao fechar o canal");
        }

        _channel = null;
    }
}

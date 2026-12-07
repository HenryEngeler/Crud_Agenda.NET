using System.Text;
using Agenda.Application.Abstractions;
using Agenda.Domain.Contacts;
using Agenda.Infrastructure.Messaging;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Messaging;

[Collection(MessagingCollection.Name)]
public class AuditConsumerServiceTests(MessagingFixture fx) : IAsyncLifetime
{
    private ServiceProvider _services = null!;
    private AuditConsumerService _consumer = null!;

    public async Task InitializeAsync()
    {
        await fx.PurgeQueuesAsync();

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = fx.PostgresConnectionString,
            ["RabbitMq:HostName"] = fx.Options.HostName,
            ["RabbitMq:Port"] = fx.Options.Port.ToString(),
            ["RabbitMq:UserName"] = "agenda",
            ["RabbitMq:Password"] = "agenda",
        }).Build();

        _services = new ServiceCollection()
            .AddLogging()
            .AddPersistence(configuration)
            .AddMessaging(configuration)
            .AddSingleton<AuditConsumerService>()
            .BuildServiceProvider();

        _consumer = _services.GetRequiredService<AuditConsumerService>();
        await _consumer.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _consumer.StopAsync(CancellationToken.None);
        await _services.DisposeAsync();
    }

    private async Task<int> CountAsync(Guid contactId)
    {
        await using var conn = await fx.DataSource.OpenConnectionAsync();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM contact_audit_logs WHERE contact_id = @contactId", new { contactId });
    }

    private static ContactCreated NewEvent(Guid contactId) =>
        new(contactId, Guid.NewGuid(), "Ana Souza", "ana@mail.com", "11912345678", false, DateTime.UtcNow);

    private static async Task PublishRawAsync(IChannel channel, string messageId, string type, byte[] body)
        => await channel.BasicPublishAsync(RabbitMqTopology.Exchange, "contact.created", mandatory: false,
            new BasicProperties { MessageId = messageId, Type = type, DeliveryMode = DeliveryModes.Persistent }, body);

    [Fact]
    public async Task Evento_publicado_vira_linha_de_auditoria()
    {
        var contactId = Guid.NewGuid();

        await _services.GetRequiredService<IEventPublisher>().PublishAsync([NewEvent(contactId)], CancellationToken.None);

        await MessagingFixture.WaitUntilAsync(async () => await CountAsync(contactId) == 1);
    }

    [Fact]
    public async Task Fila_removida_o_consumidor_se_reinscreve()
    {
        await using (var admin = await fx.OpenChannelAsync())
        {
            // Só remove depois que o consumidor estiver inscrito (StartAsync retorna antes disso).
            await MessagingFixture.WaitUntilAsync(async () =>
                (await admin.QueueDeclarePassiveAsync(RabbitMqTopology.AuditQueue)).ConsumerCount == 1);
            await admin.QueueDeleteAsync(RabbitMqTopology.AuditQueue);
        }

        // Recria a fila (o consumidor antigo foi cancelado pelo broker) e publica nela.
        var contactId = Guid.NewGuid();
        await using (await fx.OpenChannelAsync()) { }
        await _services.GetRequiredService<IEventPublisher>().PublishAsync([NewEvent(contactId)], CancellationToken.None);

        await MessagingFixture.WaitUntilAsync(async () => await CountAsync(contactId) == 1, timeoutSeconds: 20);
    }

    [Fact]
    public async Task Mensagem_invalida_vai_para_dlq_e_a_proxima_e_processada()
    {
        var validContact = Guid.NewGuid();
        await using var channel = await fx.OpenChannelAsync();

        await PublishRawAsync(channel, Guid.CreateVersion7().ToString(), "Created", Encoding.UTF8.GetBytes("lixo"));
        await _services.GetRequiredService<IEventPublisher>().PublishAsync([NewEvent(validContact)], CancellationToken.None);

        await MessagingFixture.WaitUntilAsync(async () => await CountAsync(validContact) == 1);
        await MessagingFixture.WaitUntilAsync(async () =>
            await channel.MessageCountAsync(RabbitMqTopology.DeadLetterQueue) == 1);
    }

    [Fact]
    public async Task Reentrega_da_mesma_mensagem_nao_duplica()
    {
        var contactId = Guid.NewGuid();
        var messageId = Guid.CreateVersion7().ToString();
        var body = Encoding.UTF8.GetBytes(
            $$"""{"contactId":"{{contactId}}","userId":"{{Guid.NewGuid()}}","occurredAt":"2026-12-06T12:00:00Z"}""");
        await using var channel = await fx.OpenChannelAsync();

        await PublishRawAsync(channel, messageId, "Created", body);
        await PublishRawAsync(channel, messageId, "Created", body);

        await MessagingFixture.WaitUntilAsync(async () =>
            await channel.MessageCountAsync(RabbitMqTopology.AuditQueue) == 0 && await CountAsync(contactId) == 1);
        await Task.Delay(300);
        (await CountAsync(contactId)).ShouldBe(1);
        (await channel.MessageCountAsync(RabbitMqTopology.DeadLetterQueue)).ShouldBe(0u);
    }

}

[Collection(MessagingCollection.Name)]
public class AuditConsumerWithDatabaseDownTests(MessagingFixture fx)
{
    [Fact]
    public async Task Banco_fora_do_ar_devolve_a_mensagem_para_a_fila()
    {
        await fx.PurgeQueuesAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1",
            ["RabbitMq:HostName"] = fx.Options.HostName,
            ["RabbitMq:Port"] = fx.Options.Port.ToString(),
            ["RabbitMq:UserName"] = "agenda",
            ["RabbitMq:Password"] = "agenda",
        }).Build();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddPersistence(configuration)
            .AddMessaging(configuration)
            .AddSingleton<AuditConsumerService>()
            .BuildServiceProvider();
        var consumer = services.GetRequiredService<AuditConsumerService>();
        await consumer.StartAsync(CancellationToken.None);

        await services.GetRequiredService<IEventPublisher>().PublishAsync(
            [new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow)], CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(3)); // ao menos uma tentativa + espera de retry

        await consumer.StopAsync(CancellationToken.None);

        await using var channel = await fx.OpenChannelAsync();
        await MessagingFixture.WaitUntilAsync(async () => await channel.MessageCountAsync(RabbitMqTopology.AuditQueue) == 1);
        (await channel.MessageCountAsync(RabbitMqTopology.DeadLetterQueue)).ShouldBe(0u);
    }
}

/// <summary>
/// Queda da conexão com recovery automático: o consumidor perdido é descartado e recriado pelo laço,
/// sem ficar duplicado (o recovery da biblioteca não traz de volta o canal descartado).
/// </summary>
[Collection(MessagingCollection.Name)]
public class AuditConsumerRecoveryTests(MessagingFixture fx)
{
    [Fact]
    public async Task Queda_da_conexao_nao_duplica_o_consumidor()
    {
        await fx.PurgeQueuesAsync();
        var clientName = $"consumer-recovery-{Guid.NewGuid():N}";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = fx.PostgresConnectionString,
            ["RabbitMq:HostName"] = fx.Options.HostName,
            ["RabbitMq:Port"] = fx.Options.Port.ToString(),
            ["RabbitMq:UserName"] = "agenda",
            ["RabbitMq:Password"] = "agenda",
            ["RabbitMq:ClientName"] = clientName,
        }).Build();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddPersistence(configuration)
            .AddMessaging(configuration)
            .AddSingleton<AuditConsumerService>()
            .BuildServiceProvider();
        var consumer = services.GetRequiredService<AuditConsumerService>();
        await consumer.StartAsync(CancellationToken.None);

        try
        {
            await using var admin = await fx.OpenChannelAsync();
            async Task<uint> ConsumersAsync() =>
                (await admin.QueueDeclarePassiveAsync(RabbitMqTopology.AuditQueue)).ConsumerCount;

            await MessagingFixture.WaitUntilAsync(async () => await ConsumersAsync() == 1);
            await fx.ForceCloseConnectionsAsync(clientName);

            // Durante e depois do recovery: nunca mais de um consumidor, e volta a ter um.
            var max = 0u;
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < deadline)
            {
                max = Math.Max(max, await ConsumersAsync());
                await Task.Delay(200);
            }
            max.ShouldBe(1u);
            (await ConsumersAsync()).ShouldBe(1u);

            var contactId = Guid.NewGuid();
            var body = Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(
                new ContactCreated(contactId, Guid.NewGuid(), "Ana Souza", "ana@mail.com", "11912345678", false, DateTime.UtcNow),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
            await admin.BasicPublishAsync(RabbitMqTopology.Exchange, "contact.created", mandatory: false,
                new BasicProperties { MessageId = Guid.CreateVersion7().ToString(), Type = "Created", DeliveryMode = DeliveryModes.Persistent }, body);

            await MessagingFixture.WaitUntilAsync(async () =>
            {
                await using var conn = await fx.DataSource.OpenConnectionAsync();
                return await conn.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM contact_audit_logs WHERE contact_id = @contactId", new { contactId }) == 1;
            });
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
        }
    }
}

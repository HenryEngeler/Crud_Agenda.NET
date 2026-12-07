using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Agenda.Application.Abstractions;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Messaging;

[Collection(MessagingCollection.Name)]
public class RabbitMqEventPublisherTests(MessagingFixture fx) : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => Now;
    }

    public Task InitializeAsync() => fx.PurgeQueuesAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private static RabbitMqEventPublisher Publisher(RabbitMqOptions options) => new(
        new RabbitMqConnection(Options.Create(options), NullLogger<RabbitMqConnection>.Instance),
        NullLogger<RabbitMqEventPublisher>.Instance,
        new FixedClock());

    [Fact]
    public async Task Publica_evento_na_fila_de_auditoria_com_metadados()
    {
        var contactId = Guid.NewGuid();
        var created = new ContactCreated(contactId, Guid.NewGuid(), "Ana Souza", "ana@mail.com", "11912345678", true, Now);

        await Publisher(fx.Options).PublishAsync([created], CancellationToken.None);

        await using var channel = await fx.OpenChannelAsync();
        var message = (await channel.BasicGetAsync(RabbitMqTopology.AuditQueue, autoAck: true)).ShouldNotBeNull();
        message.RoutingKey.ShouldBe("contact.created");
        message.BasicProperties.Type.ShouldBe("Created");
        Guid.TryParse(message.BasicProperties.MessageId, out _).ShouldBeTrue();
        message.BasicProperties.Persistent.ShouldBeTrue();
        message.BasicProperties.ContentType.ShouldBe("application/json");
        Encoding.UTF8.GetString(message.Body.Span).ShouldContain($"\"contactId\":\"{contactId}\"");
    }

    [Fact]
    public async Task Exchange_removido_e_redeclarado_nas_publicacoes_seguintes()
    {
        var publisher = Publisher(fx.Options);
        await publisher.PublishAsync([new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), Now)], CancellationToken.None);
        await using (var admin = await fx.OpenChannelAsync())
        {
            await admin.ExchangeDeleteAsync(RabbitMqTopology.Exchange);
            await admin.QueuePurgeAsync(RabbitMqTopology.AuditQueue);
        }

        var contactId = Guid.NewGuid();
        await publisher.PublishAsync([new ContactDeleted(contactId, Guid.NewGuid(), Now)], CancellationToken.None);
        await publisher.PublishAsync([new ContactDeleted(contactId, Guid.NewGuid(), Now)], CancellationToken.None);

        await using var channel = await fx.OpenChannelAsync();
        (await channel.MessageCountAsync(RabbitMqTopology.AuditQueue)).ShouldBeGreaterThanOrEqualTo(1u);
    }

    [Fact]
    public async Task Publica_os_quatro_tipos_com_as_rotas_certas()
    {
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        IDomainEvent[] events =
        [
            new ContactCreated(id, user, "Ana Souza", "ana@mail.com", "11912345678", false, Now),
            new ContactUpdated(id, user, "Ana Lima", "ana@mail.com", "11912345678", Now),
            new ContactFavoriteToggled(id, user, true, Now),
            new ContactDeleted(id, user, Now),
        ];

        await Publisher(fx.Options).PublishAsync(events, CancellationToken.None);

        await using var channel = await fx.OpenChannelAsync();
        var keys = new List<string>();
        for (var i = 0; i < 4; i++)
            keys.Add((await channel.BasicGetAsync(RabbitMqTopology.AuditQueue, autoAck: true))!.RoutingKey);
        keys.ShouldBe(["contact.created", "contact.updated", "contact.favorite-toggled", "contact.deleted"]);
    }

    [Fact]
    public async Task Broker_indisponivel_nao_lanca()
    {
        var options = fx.Options;
        options.Port = 1; // nada escutando aqui

        await Should.NotThrowAsync(() => Publisher(options).PublishAsync(
            [new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), Now)], CancellationToken.None));
    }

    /// <summary>Servidor TCP que aceita a conexão e nunca responde (broker travado / pacotes descartados).</summary>
    private static TcpListener SilentBroker()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            var held = new List<TcpClient>();
            try { while (true) held.Add(await listener.AcceptTcpClientAsync()); } catch { /* parado */ }
        });
        return listener;
    }

    [Fact]
    public async Task Broker_que_nao_responde_nao_segura_requests_concorrentes()
    {
        using var listener = SilentBroker();
        var options = fx.Options;
        options.HostName = "127.0.0.1";
        options.Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        options.PublishTimeoutSeconds = 1;
        var publisher = Publisher(options);
        var stopwatch = Stopwatch.StartNew();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => publisher.PublishAsync(
            [new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), Now)], CancellationToken.None)));

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(3));
        listener.Stop();
    }

    [Fact]
    public async Task Apos_falha_o_circuito_evita_novas_tentativas_imediatas()
    {
        using var listener = SilentBroker();
        var options = fx.Options;
        options.HostName = "127.0.0.1";
        options.Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        options.PublishTimeoutSeconds = 1;
        var publisher = Publisher(options);
        await publisher.PublishAsync([new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), Now)], CancellationToken.None);

        var stopwatch = Stopwatch.StartNew();
        await publisher.PublishAsync([new ContactDeleted(Guid.NewGuid(), Guid.NewGuid(), Now)], CancellationToken.None);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(300));
        listener.Stop();
    }
}

[Collection(MessagingCollection.Name)]
public class RabbitMqConnectionTests(MessagingFixture fx)
{
    private RabbitMqConnection NewConnection(string clientName)
    {
        var options = fx.Options;
        options.ClientName = clientName;
        return new RabbitMqConnection(Options.Create(options), NullLogger<RabbitMqConnection>.Instance);
    }

    [Fact]
    public async Task Queda_pelo_broker_e_recuperada_sem_abrir_outra_conexao()
    {
        var name = $"teste-{Guid.NewGuid():N}";
        await using var connection = NewConnection(name);
        var first = await connection.GetAsync(CancellationToken.None);

        await fx.ForceCloseConnectionsAsync(name);
        await MessagingFixture.WaitUntilAsync(() => Task.FromResult(!first.IsOpen), timeoutSeconds: 5);

        // Durante a recuperação: falha rápido em vez de abrir uma segunda conexão.
        await Should.ThrowAsync<BrokerUnavailableException>(() => connection.GetAsync(CancellationToken.None));

        await MessagingFixture.WaitUntilAsync(() => Task.FromResult(first.IsOpen), timeoutSeconds: 20);
        (await connection.GetAsync(CancellationToken.None)).ShouldBeSameAs(first);
    }

    [Fact]
    public async Task Conexao_fechada_pela_aplicacao_e_recriada()
    {
        await using var connection = NewConnection($"teste-{Guid.NewGuid():N}");
        var first = await connection.GetAsync(CancellationToken.None);
        await first.CloseAsync();

        var second = await connection.GetAsync(CancellationToken.None);

        second.ShouldNotBeSameAs(first);
        second.IsOpen.ShouldBeTrue();
    }
}

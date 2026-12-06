using System.Text;
using Agenda.Application.Abstractions;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Infrastructure.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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
}

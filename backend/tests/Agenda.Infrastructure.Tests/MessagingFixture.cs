using Agenda.Infrastructure.Messaging;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Agenda.Infrastructure.Tests;

[CollectionDefinition(Name)]
public sealed class MessagingCollection : ICollectionFixture<MessagingFixture>
{
    public const string Name = "messaging";
}

/// <summary>PostgreSQL (migrado) + RabbitMQ reais para os testes de mensageria.</summary>
public sealed class MessagingFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("agenda")
        .WithPassword("agenda")
        .Build();

    private IConnection? _connection;

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public RabbitMqOptions Options => new()
    {
        HostName = _rabbit.Hostname,
        Port = _rabbit.GetMappedPublicPort(5672),
        UserName = "agenda",
        Password = "agenda",
    };

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        DataSource = NpgsqlDataSource.Create(PostgresConnectionString);
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
        await DataSource.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
    }

    public AgendaDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AgendaDbContext>()
            .UseNpgsql(PostgresConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    /// <summary>Canal "de teste" para inspecionar filas e publicar mensagens cruas.</summary>
    public async Task<IChannel> OpenChannelAsync()
    {
        _connection ??= await new ConnectionFactory
        {
            HostName = Options.HostName!, Port = Options.Port, UserName = "agenda", Password = "agenda",
        }.CreateConnectionAsync();
        var channel = await _connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(channel, CancellationToken.None);
        return channel;
    }

    /// <summary>Esvazia as filas para isolar os testes.</summary>
    public async Task PurgeQueuesAsync()
    {
        await using var channel = await OpenChannelAsync();
        await channel.QueuePurgeAsync(RabbitMqTopology.AuditQueue);
        await channel.QueuePurgeAsync(RabbitMqTopology.DeadLetterQueue);
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, int timeoutSeconds = 10)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
                return;
            await Task.Delay(100);
        }
        throw new TimeoutException("Condição não satisfeita a tempo.");
    }
}

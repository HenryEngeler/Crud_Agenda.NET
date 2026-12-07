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
        .WithPortBinding(15672, assignRandomHostPort: true)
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

    /// <summary>Derruba, pelo lado do broker, as conexões com o nome informado (simula queda de rede/restart).</summary>
    public async Task ForceCloseConnectionsAsync(string clientName)
    {
        using var http = new HttpClient { BaseAddress = new Uri($"http://{_rabbit.Hostname}:{_rabbit.GetMappedPublicPort(15672)}") };
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("agenda:agenda")));

        await WaitUntilAsync(async () =>
        {
            var json = await http.GetStringAsync("/api/connections");
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var names = doc.RootElement.EnumerateArray()
                .Where(c => c.GetProperty("client_properties").TryGetProperty("connection_name", out var n) && n.GetString() == clientName)
                .Select(c => c.GetProperty("name").GetString()!)
                .ToList();
            foreach (var name in names)
                await http.DeleteAsync($"/api/connections/{Uri.EscapeDataString(name)}");
            return names.Count > 0;
        }, timeoutSeconds: 15);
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

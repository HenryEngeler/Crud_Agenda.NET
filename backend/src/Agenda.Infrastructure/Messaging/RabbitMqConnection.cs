using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Agenda.Infrastructure.Messaging;

/// <summary>Broker fora do ar ou conexão em recuperação: falha rápida, sem nova tentativa imediata.</summary>
public sealed class BrokerUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Conexão única por processo, criada sob demanda.
/// - Queda de rede/restart do broker: a própria conexão se recupera (automatic recovery);
///   enquanto isso, <see cref="GetAsync"/> falha rápido em vez de abrir outra conexão.
/// - Falha ao conectar: circuito aberto por <see cref="CircuitBreakDuration"/>, para que
///   requests concorrentes não fiquem cada uma esperando o próprio timeout.
/// </summary>
public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options, ILogger<RabbitMqConnection> logger) : IAsyncDisposable
{
    public static readonly TimeSpan CircuitBreakDuration = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private DateTime _retryAfter = DateTime.MinValue;

    public RabbitMqOptions Settings => options.Value;

    public async Task<IConnection> GetAsync(CancellationToken ct)
    {
        if (TryCurrent() is { } current)
            return current;

        await _lock.WaitAsync(ct);
        try
        {
            if (TryCurrent() is { } existing)
                return existing;

            if (DateTime.UtcNow < _retryAfter)
                throw new BrokerUnavailableException("RabbitMQ indisponível (aguardando nova tentativa).");

            if (_connection is not null)
            {
                await _connection.DisposeAsync(); // fechada pela aplicação: não será recuperada
                _connection = null;
            }

            return _connection = await ConnectAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Conexão aberta; null se precisa criar; lança se a conexão existente está se recuperando.</summary>
    private IConnection? TryCurrent()
    {
        var connection = _connection;
        if (connection is null)
            return null;
        if (connection.IsOpen)
            return connection;
        if (connection.CloseReason?.Initiator != ShutdownInitiator.Application)
            throw new BrokerUnavailableException("Conexão com o RabbitMQ em recuperação.");
        return null;
    }

    private async Task<IConnection> ConnectAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var factory = new ConnectionFactory
        {
            HostName = settings.HostName ?? "localhost",
            Port = settings.Port,
            UserName = settings.UserName,
            Password = settings.Password,
            VirtualHost = settings.VirtualHost,
            AutomaticRecoveryEnabled = true,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            HandshakeContinuationTimeout = TimeSpan.FromSeconds(5),
            ClientProvidedName = settings.ClientName ?? AppDomain.CurrentDomain.FriendlyName,
        };

        try
        {
            var connection = await factory.CreateConnectionAsync(ct);
            logger.LogInformation("Conectado ao RabbitMQ em {Host}:{Port}", factory.HostName, factory.Port);
            return connection;
        }
        catch (Exception ex)
        {
            _retryAfter = DateTime.UtcNow + CircuitBreakDuration;
            throw new BrokerUnavailableException($"Não foi possível conectar ao RabbitMQ em {factory.HostName}:{factory.Port}.", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
        _lock.Dispose();
    }
}

using Google.Protobuf;
using RabbitMQ.Client;

namespace ProtoIcd.RabbitMq;

/// <summary>Sends messages to their addresses in the configuration. It can be used by several threads.</summary>
public sealed class IcdPublisher : IAsyncDisposable
{
    internal const string ContentType = "application/x-protobuf";

    private readonly RmqConfiguration _configuration;
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly SemaphoreSlim _turn = new(1, 1);

    private IcdPublisher(RmqConfiguration configuration, IConnection connection, IChannel channel) =>
        (_configuration, _connection, _channel) = (configuration, connection, channel);

    /// <summary>Connects to the broker, and creates the exchanges that do not exist.</summary>
    /// <param name="configuration">The broker and the addresses.</param>
    /// <param name="clientName">The name of this program in the list of connections of the broker.</param>
    /// <param name="cancellationToken">Stops connecting.</param>
    public static async Task<IcdPublisher> ConnectAsync(RmqConfiguration configuration, string clientName, CancellationToken cancellationToken = default)
    {
        var connection = await configuration.Broker(clientName).CreateConnectionAsync(cancellationToken);
        try
        {
            var confirmed = new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
            var channel = await connection.CreateChannelAsync(confirmed, cancellationToken);
            await channel.CreateExchangesAsync(configuration.Components.Exchanges, cancellationToken);
            return new IcdPublisher(configuration, connection, channel);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Sends a message, and returns when the broker has accepted it. This does not mean that somebody receives it:
    /// the broker drops a message if no queue wants it.
    /// </summary>
    public async Task PublishAsync(IMessage message, CancellationToken cancellationToken = default)
    {
        var address = _configuration.AddressOf(message.Descriptor.FullName);
        var properties = new BasicProperties
        {
            ContentType = ContentType,
            Type = message.Descriptor.FullName,
            MessageId = Guid.NewGuid().ToString(),
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
        };
        var body = message.ToByteArray();

        await _turn.WaitAsync(cancellationToken);
        try
        {
            await _channel.BasicPublishAsync(address.ExchangeName, address.RoutingKey, mandatory: false, properties, body, cancellationToken);
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>Closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
        _turn.Dispose();
    }
}

using Google.Protobuf;
using Google.Protobuf.Reflection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ProtoIcd.RabbitMq;

/// <summary>What the broker knows about a received message.</summary>
/// <param name="Type">The full name in the ICD, or null if the sender did not write it.</param>
/// <param name="Exchange">The exchange that the message was sent to.</param>
/// <param name="RoutingKey">The routing key that the message was sent with.</param>
/// <param name="SentAt">The time of sending in whole seconds, or null if the sender did not write it.</param>
public sealed record IcdDelivery(string? Type, string Exchange, string RoutingKey, DateTimeOffset? SentAt);

/// <summary>Receives messages and gives each one, already decoded, to the handler for its class.</summary>
public sealed class IcdSubscriber : IAsyncDisposable
{
    private readonly RmqConfiguration _configuration;
    private readonly IcdCatalog _catalog;
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly Action<Exception, IcdDelivery> _onError;
    private readonly Dictionary<MessageDescriptor, Func<IMessage, IcdDelivery, Task>> _handlers = [];
    private Func<IMessage, IcdDelivery, Task>? _other;
    private bool _started;

    private IcdSubscriber(
        RmqConfiguration configuration, IcdCatalog catalog, IConnection connection, IChannel channel, Action<Exception, IcdDelivery> onError) =>
        (_configuration, _catalog, _connection, _channel, _onError) = (configuration, catalog, connection, channel, onError);

    /// <summary>Connects to the broker.</summary>
    /// <param name="configuration">The broker and its queues.</param>
    /// <param name="catalog">The messages of the ICD.</param>
    /// <param name="clientName">The name of this program in the list of connections of the broker.</param>
    /// <param name="onError">Is called for a message that cannot be decoded or has no handler, and if a handler fails. The message is then rejected, not repeated.</param>
    /// <param name="cancellationToken">Stops connecting.</param>
    public static async Task<IcdSubscriber> ConnectAsync(
        RmqConfiguration configuration, IcdCatalog catalog, string clientName, Action<Exception, IcdDelivery> onError,
        CancellationToken cancellationToken = default)
    {
        var connection = await configuration.Broker(clientName).CreateConnectionAsync(cancellationToken);
        try
        {
            var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            return new IcdSubscriber(configuration, catalog, connection, channel, onError);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Chooses what happens with each received <typeparamref name="T"/>. Call it before <see cref="StartAsync"/>.</summary>
    public IcdSubscriber On<T>(Func<T, IcdDelivery, Task> handler)
        where T : IMessage<T>, new()
    {
        RequireNotStarted();
        _handlers.Add(new T().Descriptor, (message, delivery) => handler((T)message, delivery));
        return this;
    }

    /// <summary>Chooses what happens with all messages that have no handler of their own, for example in a monitor.</summary>
    public IcdSubscriber OnOther(Func<IMessage, IcdDelivery, Task> handler)
    {
        RequireNotStarted();
        _other = handler;
        return this;
    }

    /// <summary>Creates the queue and its bindings as defined in the configuration, and starts to receive.</summary>
    /// <param name="queueName">The name of a queue in the configuration.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    public async Task StartAsync(string queueName, CancellationToken cancellationToken = default)
    {
        RequireNotStarted();
        var queue = _configuration.Components.Queues.FirstOrDefault(q => q.Name == queueName)
            ?? throw new ArgumentException($"The configuration has no queue \"{queueName}\".", nameof(queueName));
        _started = true;

        var exchanges = queue.QueueToExchangeBindings.Select(b => b.ExchangeName).ToHashSet();
        await _channel.CreateExchangesAsync(_configuration.Components.Exchanges.Where(e => exchanges.Contains(e.Name)), cancellationToken);
        await _channel.QueueDeclareAsync(queue.Name, queue.Durable, queue.Exclusive, queue.AutoDelete, cancellationToken: cancellationToken);
        foreach (var binding in queue.QueueToExchangeBindings)
        {
            await _channel.QueueBindAsync(queue.Name, binding.ExchangeName, binding.BindingKey, cancellationToken: cancellationToken);
        }

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 50, global: false, cancellationToken);
        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += (_, received) => ReceiveAsync(received, confirm: !queue.AutoAckMessageToServer);
        await _channel.BasicConsumeAsync(queue.Name, queue.AutoAckMessageToServer, consumer, cancellationToken);
    }

    /// <summary>Closes the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private void RequireNotStarted()
    {
        if (_started)
        {
            throw new InvalidOperationException("The subscriber is already started.");
        }
    }

    private async Task ReceiveAsync(BasicDeliverEventArgs received, bool confirm)
    {
        var properties = received.BasicProperties;
        var delivery = new IcdDelivery(
            properties.Type, received.Exchange, received.RoutingKey,
            properties.IsTimestampPresent() ? DateTimeOffset.FromUnixTimeSeconds(properties.Timestamp.UnixTime) : null);
        try
        {
            var message = _catalog.Decode(delivery.Type ?? TypeAt(delivery), received.Body.Span);
            var handler = _handlers.GetValueOrDefault(message.Descriptor) ?? _other
                ?? throw new InvalidDataException($"This program has no handler for {message.Descriptor.FullName}.");
            await handler(message, delivery);
        }
        catch (Exception e)
        {
            if (confirm)
            {
                // Without this, one bad message would come back forever. A dead letter exchange can keep rejected messages.
                await _channel.BasicNackAsync(received.DeliveryTag, multiple: false, requeue: false);
            }

            _onError(e, delivery);
            return;
        }

        if (confirm)
        {
            await _channel.BasicAckAsync(received.DeliveryTag, multiple: false);
        }
    }

    /// <summary>A sender without this package may not write the type. Then only one message may have the address.</summary>
    private string TypeAt(IcdDelivery delivery)
    {
        var types = _configuration.Components.Messages
            .Where(m => m.ExchangeName == delivery.Exchange && m.RoutingKey == delivery.RoutingKey).Select(m => m.Type).ToList();
        return types.Count == 1
            ? types[0]
            : throw new InvalidDataException($"The message has no type, and the configuration has {types.Count} messages with its address.");
    }
}

using System.Threading.Channels;
using Google.Protobuf;
using ProtoIcd.RabbitMq;
using RabbitMQ.Client;
using TownBakery.Common.V1;
using TownBakery.Oven.V1;
using Xunit;

namespace Tests;

/// <summary>The tests with the name "Broker" need the running RabbitMQ of RmqConfiguration.json.</summary>
public class MessagingTests
{
    private static readonly OvenReading Reading = new()
    {
        Dough = new Dough { Core = 32.5, Weight = 0.8 }, Temperature = 220, Mode = OvenMode.Bake,
    };

    private readonly RmqConfiguration _configuration = RmqConfiguration.Load(Path.Combine(AppContext.BaseDirectory, "RmqConfiguration.json"));
    private readonly IcdCatalog _catalog = new(typeof(OvenReading).Assembly);

    [Fact]
    public void Text_and_plain_values_of_the_file_are_read()
    {
        Assert.Equal(5672, _configuration.Port);
        Assert.Equal(10000, _configuration.AdditionalConfiguration.SleepBeforePerformingRecoveryInMilliseconds);
        Assert.True(_configuration.Components.Queues[0].Exclusive);
        Assert.False(_configuration.Components.Queues[0].Durable);
        Assert.False(Read("""{ "HostName": "h", "AdditionalConfiguration": { "UseRecovery": false } }""").AdditionalConfiguration.UseRecovery);
    }

    [Fact]
    public void Unknown_parts_of_the_file_are_ignored() =>
        Assert.Equal("h", Read("""{ "HostName": "h", "RabbitMQComponentsDefinition": { "Handlers": [ { "ClassName": "X" } ] } }""").HostName);

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "HostName": "h", "Port": "abc" }""")]
    [InlineData("""{ "HostName": "h", "RabbitMQComponentsDefinition": { "Messages": [ { "Type": "a.B", "ExchangeName": "missing" } ] } }""")]
    [InlineData("""{ "HostName": "h", "RabbitMQComponentsDefinition": { "Exchanges": [ { "Name": "e", "Durable": "maybe" } ] } }""")]
    public void A_wrong_file_is_refused(string json) => Assert.Throws<InvalidDataException>(() => Read(json));

    [Fact]
    public void A_message_without_an_address_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => _configuration.AddressOf(Dough.Descriptor.FullName));

    [Fact]
    public void Bytes_are_decoded() => Assert.Equal(Reading, _catalog.Decode("oven.v1.OvenReading", Reading.ToByteArray()));

    [Theory]
    [InlineData("oven.v1.Unknown", new byte[0])]
    [InlineData("oven.v1.OvenReading", new byte[] { 0x0A, 0xFF })]
    public void Unknown_types_and_damaged_bytes_are_refused(string type, byte[] body) =>
        Assert.Throws<InvalidDataException>(() => _catalog.Decode(type, body));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Broker_delivers_the_same_messages(bool autoAck)
    {
        var (configuration, queue) = WithOwnQueue(autoAck);
        var received = Channel.CreateUnbounded<(OvenReading Message, IcdDelivery Delivery)>();
        await using var subscriber = await IcdSubscriber.ConnectAsync(configuration, _catalog, "test", (e, _) => received.Writer.TryComplete(e));
        subscriber.On<OvenReading>(async (message, delivery) => await received.Writer.WriteAsync((message, delivery)));
        await subscriber.StartAsync(queue);

        await using var publisher = await IcdPublisher.ConnectAsync(configuration, "test");
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => publisher.PublishAsync(new OvenReading(Reading) { Temperature = i })));

        var temperatures = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            var (message, delivery) = await received.Reader.ReadAsync(Limit());
            temperatures.Add(message.Temperature);
            Assert.Equal(Reading.Dough, message.Dough);
            Assert.Equal(("oven.v1.OvenReading", "bakery", "bakery.oven.reading"), (delivery.Type, delivery.Exchange, delivery.RoutingKey));
            Assert.NotNull(delivery.SentAt);
        }

        Assert.Equal(Enumerable.Range(0, 20).Select(i => (double)i), temperatures.Order());
    }

    [Fact]
    public async Task Broker_continues_after_a_bad_message_and_a_failed_handler()
    {
        var (configuration, queue) = WithOwnQueue(autoAck: false);
        var errors = Channel.CreateUnbounded<Exception>();
        var received = Channel.CreateUnbounded<IMessage>();
        await using var subscriber = await IcdSubscriber.ConnectAsync(configuration, _catalog, "test", (e, _) => errors.Writer.TryWrite(e));
        subscriber.OnOther((message, _) => message is OvenReading { Temperature: < 0 }
            ? throw new InvalidOperationException("Too cold.")
            : received.Writer.WriteAsync(message).AsTask());
        await subscriber.StartAsync(queue);

        // Another program, which does not write the type.
        await using var connection = await new ConnectionFactory
        {
            HostName = configuration.HostName, UserName = configuration.Username, Password = configuration.Password,
        }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.BasicPublishAsync("bakery", "bakery.oven.reading", new byte[] { 0x0A, 0xFF });
        Assert.IsType<InvalidDataException>(await errors.Reader.ReadAsync(Limit()));
        await channel.BasicPublishAsync("bakery", "bakery.oven.unknown", Reading.ToByteArray());
        Assert.IsType<InvalidDataException>(await errors.Reader.ReadAsync(Limit()));
        await channel.BasicPublishAsync("bakery", "bakery.oven.reading", Reading.ToByteArray());
        Assert.Equal(Reading, await received.Reader.ReadAsync(Limit()));

        await using var publisher = await IcdPublisher.ConnectAsync(configuration, "test");
        await publisher.PublishAsync(new OvenReading { Temperature = -1 });
        Assert.IsType<InvalidOperationException>(await errors.Reader.ReadAsync(Limit()));
        await publisher.PublishAsync(Reading);
        Assert.Equal(Reading, await received.Reader.ReadAsync(Limit()));
        Assert.False(errors.Reader.TryRead(out _));
    }

    private static CancellationToken Limit() => new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;

    private static RmqConfiguration Read(string json)
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, json);
            return RmqConfiguration.Load(file);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>The queue is exclusive, so the broker deletes it at the end of the test.</summary>
    private (RmqConfiguration Configuration, string Queue) WithOwnQueue(bool autoAck)
    {
        var queue = _configuration.Components.Queues[0] with { Name = $"test-{Guid.NewGuid()}", AutoAckMessageToServer = autoAck };
        return (_configuration with { Components = _configuration.Components with { Queues = [queue] } }, queue.Name);
    }
}

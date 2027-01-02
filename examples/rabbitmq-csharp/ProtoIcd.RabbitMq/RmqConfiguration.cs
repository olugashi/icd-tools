using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;

namespace ProtoIcd.RabbitMq;

/// <summary>
/// The connection to the broker, and its exchanges, queues and addresses. All of this is outside the ICD, which
/// describes only the messages. Numbers and true or false can also be written as text, such as <c>"true"</c>.
/// </summary>
public sealed record RmqConfiguration
{
    private static readonly JsonSerializerOptions Json = new()
    {
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        RespectNullableAnnotations = true,
        Converters = { new TextOrBoolean() },
    };

    /// <summary>The virtual host.</summary>
    public string VirtualHost { get; init; } = "/";

    /// <summary>The name or the address of the server.</summary>
    public required string HostName { get; init; }

    /// <summary>The AMQP port.</summary>
    public int Port { get; init; } = 5672;

    /// <summary>The user.</summary>
    public string Username { get; init; } = "";

    /// <summary>The password. The environment variable RMQ_PASSWORD replaces it.</summary>
    public string Password { get; init; } = "";

    /// <summary>What happens after a broken connection.</summary>
    public RmqRecovery AdditionalConfiguration { get; init; } = new();

    /// <summary>The exchanges, queues and addresses.</summary>
    [JsonPropertyName("RabbitMQComponentsDefinition")]
    public RmqComponents Components { get; init; } = new();

    /// <summary>Reads a file. RMQ_HOSTNAME, RMQ_USERNAME and RMQ_PASSWORD replace its values if they are set.</summary>
    /// <exception cref="InvalidDataException">The file is not complete, or one part uses another part that is missing.</exception>
    public static RmqConfiguration Load(string file)
    {
        RmqConfiguration read;
        try
        {
            read = JsonSerializer.Deserialize<RmqConfiguration>(File.ReadAllText(file), Json) ?? throw new JsonException("The file is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{file} is not a valid configuration: {e.Message}", e);
        }

        read = read with
        {
            HostName = Environment.GetEnvironmentVariable("RMQ_HOSTNAME") ?? read.HostName,
            Username = Environment.GetEnvironmentVariable("RMQ_USERNAME") ?? read.Username,
            Password = Environment.GetEnvironmentVariable("RMQ_PASSWORD") ?? read.Password,
        };
        read.Check();
        return read;
    }

    /// <summary>Returns the address of a message.</summary>
    /// <param name="type">The full name in the ICD, such as <c>oven.v1.OvenReading</c>.</param>
    /// <exception cref="InvalidOperationException">The configuration has no address for this message.</exception>
    public RmqMessage AddressOf(string type) => Components.Messages.FirstOrDefault(m => m.Type == type)
        ?? throw new InvalidOperationException($"The configuration has no address for {type}. Add it to \"Messages\".");

    internal ConnectionFactory Broker(string clientName) => new()
    {
        HostName = HostName,
        Port = Port,
        VirtualHost = VirtualHost,
        UserName = Username,
        Password = Password,
        ClientProvidedName = clientName,
        AutomaticRecoveryEnabled = AdditionalConfiguration.UseRecovery,
        NetworkRecoveryInterval = TimeSpan.FromMilliseconds(AdditionalConfiguration.SleepBeforePerformingRecoveryInMilliseconds),
    };

    private void Check()
    {
        var exchanges = Components.Exchanges.Select(e => e.Name).ToHashSet();
        var used = Components.Messages.Select(m => m.ExchangeName)
            .Concat(Components.Queues.SelectMany(q => q.QueueToExchangeBindings).Select(b => b.ExchangeName));
        if (used.FirstOrDefault(name => !exchanges.Contains(name)) is { } missing)
        {
            throw new InvalidDataException($"The exchange \"{missing}\" is used, but it is not in \"Exchanges\".");
        }

        if (Components.Messages.GroupBy(m => m.Type).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new InvalidDataException($"The message {twice.Key} has more than one address.");
        }
    }

    private sealed class TextOrBoolean : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            JsonTokenType.String when bool.TryParse(reader.GetString(), out var value) => value,
            _ => throw new JsonException("The value must be true or false."),
        };

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
    }
}

/// <summary>What happens after a broken connection.</summary>
public sealed record RmqRecovery
{
    /// <summary>Connect again by itself.</summary>
    public bool UseRecovery { get; init; } = true;

    /// <summary>The time before each attempt.</summary>
    public int SleepBeforePerformingRecoveryInMilliseconds { get; init; } = 5000;
}

/// <summary>The exchanges, queues and addresses.</summary>
public sealed record RmqComponents
{
    /// <summary>All exchanges that the queues and the messages use. A program creates them if they do not exist.</summary>
    public IReadOnlyList<RmqExchange> Exchanges { get; init; } = [];

    /// <summary>The queues. A program creates only the one that it receives from.</summary>
    public IReadOnlyList<RmqQueue> Queues { get; init; } = [];

    /// <summary>Where each message is sent to. Only a program that sends needs it.</summary>
    public IReadOnlyList<RmqMessage> Messages { get; init; } = [];
}

/// <summary>An exchange.</summary>
public sealed record RmqExchange
{
    /// <summary>The name.</summary>
    public required string Name { get; init; }

    /// <summary>The type: topic, direct, fanout or headers.</summary>
    public string Type { get; init; } = ExchangeType.Topic;

    /// <summary>The exchange stays after a restart of the broker.</summary>
    public bool Durable { get; init; } = true;

    /// <summary>The exchange is deleted when nothing uses it any more.</summary>
    public bool AutoDelete { get; init; }
}

/// <summary>A queue.</summary>
public sealed record RmqQueue
{
    /// <summary>The name.</summary>
    public required string Name { get; init; }

    /// <summary>The queue stays after a restart of the broker.</summary>
    public bool Durable { get; init; } = true;

    /// <summary>Only one connection can use the queue, and it is deleted with that connection.</summary>
    public bool Exclusive { get; init; }

    /// <summary>The queue is deleted when nobody receives from it any more.</summary>
    public bool AutoDelete { get; init; }

    /// <summary>The messages that the queue gets.</summary>
    public IReadOnlyList<RmqBinding> QueueToExchangeBindings { get; init; } = [];

    /// <summary>The broker forgets a message as soon as it is sent to the program. Faster, but a crash loses messages.</summary>
    public bool AutoAckMessageToServer { get; init; }
}

/// <summary>Sends the messages of an exchange to a queue.</summary>
public sealed record RmqBinding
{
    /// <summary>The name of the exchange.</summary>
    public required string ExchangeName { get; init; }

    /// <summary>The routing key, or a pattern such as <c>bakery.#</c>.</summary>
    public string BindingKey { get; init; } = "";
}

/// <summary>The address of a message.</summary>
public sealed record RmqMessage
{
    /// <summary>The full name in the ICD, such as <c>oven.v1.OvenReading</c>.</summary>
    public required string Type { get; init; }

    /// <summary>The name of the exchange.</summary>
    public required string ExchangeName { get; init; }

    /// <summary>The routing key.</summary>
    public string RoutingKey { get; init; } = "";
}

# Send and receive ICD messages with RabbitMQ in C#

| Folder or file | What it is |
| --- | --- |
| `ProtoIcd.RabbitMq` | The shared NuGet package. It sends, receives and decodes the messages of **any** ICD |
| `RmqConfiguration.json` | The broker, exchanges, queues and addresses |
| `Sender` | Example: the oven sends one reading per second |
| `Receiver` | Example: the display shows the readings |
| `Tests` | Tests of the package, with a real broker |
| `icd/csharp` | The exported C# code of the ICD in `examples/town-bakery` |

The ICD describes only the messages. It knows nothing about RabbitMQ. Everything about RabbitMQ is in `RmqConfiguration.json`, so the same ICD also works with another broker or protocol.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and RabbitMQ on the same computer, for example with Docker:

```sh
docker run --rm -p 5672:5672 rabbitmq:4
```

Start the receiver first, and the sender in a second window:

```sh
dotnet run --project Receiver
```

```sh
dotnet run --project Sender
```

## The code

```csharp
var configuration = RmqConfiguration.Load("RmqConfiguration.json");

// Send
await using var publisher = await IcdPublisher.ConnectAsync(configuration, "oven");
await publisher.PublishAsync(new OvenReading { Temperature = 220 });

// Receive
var catalog = new IcdCatalog(typeof(OvenReading).Assembly);
await using var subscriber = await IcdSubscriber.ConnectAsync(configuration, catalog, "display", (error, delivery) => Console.Error.WriteLine(error));
subscriber.On<OvenReading>((reading, delivery) => { Console.WriteLine(reading.Temperature); return Task.CompletedTask; });
await subscriber.StartAsync("Bakery.DisplayQueue");
```

`OnOther` receives every message that has no `On<...>` of its own, already decoded. This is useful for a monitor.

## The configuration

| Part | Meaning |
| --- | --- |
| `HostName`, `Port`, `VirtualHost`, `Username`, `Password` | The connection |
| `AdditionalConfiguration` | `UseRecovery`: connect again after a broken connection. `SleepBeforePerformingRecoveryInMilliseconds`: the time before each attempt |
| `Exchanges` | Name, `Type`, `Durable`, `AutoDelete`. The values must be the same as on the broker |
| `Queues` | The queues and their bindings. `AutoAckMessageToServer`: faster, but a crash loses messages |
| `Messages` | The exchange and the routing key of each message that is sent. `Type` is the full name in the ICD: package and message |

Numbers, and true or false, can be written as text. Other parts, such as `Handlers` or `HttpApiPort`, are ignored: the handlers are in the code, where the compiler checks them.

Do not save a real password in the file. The environment variables `RMQ_PASSWORD`, `RMQ_USERNAME` and `RMQ_HOSTNAME` replace the values of the file.

## Use your own ICD

1. In proto-icd, publish the version, click **Export code** and choose C#. Build the exported project. It creates the NuGet package of your messages in `dist`.
2. Build `ProtoIcd.RabbitMq`. Its package is in `ProtoIcd.RabbitMq/dist`.
3. Add both packages to your program.
4. Copy `RmqConfiguration.json`, and enter your broker, exchanges and queues. Add a line in `Messages` for each message that your program sends.

## Good to know

- **The queue of the example is temporary.** It is deleted when the receiver stops, and messages sent in that time are lost. To keep them, set `Durable` to true, and `Exclusive` and `AutoDelete` to false.
- **Bad messages:** a message that cannot be decoded, has no handler, or whose handler fails, is reported to your `onError` and rejected. It is not repeated. To keep such messages, set a dead letter exchange with a policy of the broker.
- **The type** of each message, such as `oven.v1.OvenReading`, is in the AMQP property `type`. Without it, for example from a program in another language, the address must belong to only one entry in `Messages`.
- **The first connection is not repeated**, so the broker must run when the program starts.
- **Encryption** (TLS) is not part of the example.
- **Minimum and maximum** of the ICD are not checked.

## Test

With a running broker:

```sh
dotnet test RabbitMqSample.slnx
```

using ProtoIcd.RabbitMq;
using TownBakery.Common.V1;
using TownBakery.Oven.V1;

// Sends one oven reading per second. Ctrl+C stops it. An optional argument is the number of messages.
var count = args.Length > 0 ? int.Parse(args[0]) : int.MaxValue;
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

var configuration = RmqConfiguration.Load(Path.Combine(AppContext.BaseDirectory, "RmqConfiguration.json"));

try
{
    await using var publisher = await IcdPublisher.ConnectAsync(configuration, "oven", stop.Token);
    for (var i = 0; i < count; i++)
    {
        var reading = new OvenReading
        {
            Dough = new Dough { Core = 20 + i % 70, Weight = 0.8 },
            Temperature = 220 + Random.Shared.NextDouble(),
            Mode = OvenMode.Bake,
        };
        await publisher.PublishAsync(reading, stop.Token);
        Console.WriteLine($"Sent: {reading}");
        await Task.Delay(1000, stop.Token);
    }
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.WriteLine("Stopped.");
}

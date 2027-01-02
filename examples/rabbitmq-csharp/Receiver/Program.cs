using ProtoIcd.RabbitMq;
using TownBakery.Oven.V1;

// Shows the oven readings until Ctrl+C.
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

var configuration = RmqConfiguration.Load(Path.Combine(AppContext.BaseDirectory, "RmqConfiguration.json"));

try
{
    await using var subscriber = await IcdSubscriber.ConnectAsync(
        configuration, new IcdCatalog(typeof(OvenReading).Assembly), "display",
        (error, delivery) => Console.Error.WriteLine($"Rejected {delivery.Type} from {delivery.Exchange} {delivery.RoutingKey}: {error.Message}"), stop.Token);

    // Add one On<...> for each message that this program needs.
    subscriber.On<OvenReading>((reading, delivery) =>
    {
        Console.WriteLine($"{delivery.SentAt:HH:mm:ss} {reading.Mode}: air {reading.Temperature:F1} °C, dough {reading.Dough?.Core:F1} °C");
        return Task.CompletedTask;
    });

    await subscriber.StartAsync("Bakery.DisplayQueue", stop.Token);
    Console.WriteLine("Waiting for messages. Ctrl+C stops the program.");
    await Task.Delay(Timeout.Infinite, stop.Token);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.WriteLine("Stopped.");
}

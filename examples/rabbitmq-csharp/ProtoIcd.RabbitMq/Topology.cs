using RabbitMQ.Client;

namespace ProtoIcd.RabbitMq;

internal static class Topology
{
    public static async Task CreateExchangesAsync(this IChannel channel, IEnumerable<RmqExchange> exchanges, CancellationToken cancellationToken)
    {
        foreach (var exchange in exchanges)
        {
            await channel.ExchangeDeclareAsync(exchange.Name, exchange.Type, exchange.Durable, exchange.AutoDelete, cancellationToken: cancellationToken);
        }
    }
}

using System.Reflection;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace ProtoIcd.RabbitMq;

/// <summary>Knows all messages of an ICD, and turns received bytes into messages.</summary>
public sealed class IcdCatalog
{
    private readonly Dictionary<string, MessageDescriptor> _messages;

    /// <param name="packages">The assembly of each exported package, such as <c>typeof(OvenReading).Assembly</c>.</param>
    public IcdCatalog(params IEnumerable<Assembly> packages) => _messages = packages
        .SelectMany(p => p.GetExportedTypes())
        .Where(t => t.IsClass && typeof(IMessage).IsAssignableFrom(t))
        .Select(t => t.GetProperty("Descriptor", BindingFlags.Public | BindingFlags.Static)?.GetValue(null))
        .OfType<MessageDescriptor>()
        .ToDictionary(d => d.FullName);

    /// <summary>Turns bytes into a message.</summary>
    /// <param name="type">The full name in the ICD, such as <c>oven.v1.OvenReading</c>.</param>
    /// <param name="body">The received bytes.</param>
    /// <exception cref="InvalidDataException">The message is unknown, or the bytes are damaged.</exception>
    public IMessage Decode(string type, ReadOnlySpan<byte> body)
    {
        if (!_messages.TryGetValue(type, out var descriptor))
        {
            throw new InvalidDataException($"The ICD has no message {type}.");
        }

        try
        {
            return descriptor.Parser.ParseFrom(body);
        }
        catch (InvalidProtocolBufferException e)
        {
            throw new InvalidDataException($"The bytes are not a valid {type}.", e);
        }
    }
}

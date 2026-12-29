using System.Buffers.Binary;
using System.Text;

namespace Icd.Core.Proto;

/// <summary>A Protocol Buffers message decoded without a schema: its values by field number.</summary>
internal sealed class WireMessage
{
    private readonly Dictionary<int, List<WireValue>> _values = [];

    public IEnumerable<int> Numbers => _values.Keys;

    public static WireMessage Parse(ReadOnlyMemory<byte> data)
    {
        var message = new WireMessage();
        var position = 0;
        while (position < data.Length)
        {
            var tag = ReadVarint(data.Span, ref position);
            var number = checked((int)(tag >> 3));
            WireValue value;
            switch (tag & 7)
            {
                case 0:
                    value = new WireValue(ReadVarint(data.Span, ref position), default);
                    break;
                case 1:
                    value = new WireValue(BinaryPrimitives.ReadUInt64LittleEndian(Take(data, ref position, 8).Span), default);
                    break;
                case 2:
                    var length = ReadVarint(data.Span, ref position);
                    value = new WireValue(0, Take(data, ref position, length));
                    break;
                case 5:
                    value = new WireValue(BinaryPrimitives.ReadUInt32LittleEndian(Take(data, ref position, 4).Span), default);
                    break;
                default:
                    throw new InvalidDataException($"Wire type {tag & 7} is not supported.");
            }

            if (!message._values.TryGetValue(number, out var list))
            {
                message._values[number] = list = [];
            }

            list.Add(value);
        }

        return message;
    }

    public bool Has(int number) => _values.ContainsKey(number);

    public string String(int number) => Has(number) ? Encoding.UTF8.GetString(_values[number][^1].Bytes.Span) : "";

    public IEnumerable<string> Strings(int number) => All(number).Select(v => Encoding.UTF8.GetString(v.Bytes.Span));

    public int Int(int number) => Has(number) ? (int)(long)_values[number][^1].Number : 0;

    public bool Bool(int number) => Has(number) && _values[number][^1].Number != 0;

    public double? Double(int number) =>
        Has(number) ? BitConverter.UInt64BitsToDouble(_values[number][^1].Number) : null;

    public IEnumerable<WireMessage> Messages(int number) => All(number).Select(v => Parse(v.Bytes));

    /// <summary>Reads a singular message. If it occurs more than once, its parts are merged.</summary>
    public WireMessage Message(int number) =>
        Parse(All(number).SelectMany(v => v.Bytes.ToArray()).ToArray());

    /// <summary>Reads a repeated integer field, packed or not.</summary>
    public int[] Ints(int number)
    {
        var result = new List<int>();
        foreach (var value in All(number))
        {
            if (value.Bytes.IsEmpty)
            {
                result.Add((int)(long)value.Number);
                continue;
            }

            for (var position = 0; position < value.Bytes.Length;)
            {
                result.Add((int)(long)ReadVarint(value.Bytes.Span, ref position));
            }
        }

        return [.. result];
    }

    private List<WireValue> All(int number) => _values.GetValueOrDefault(number) ?? [];

    private static ReadOnlyMemory<byte> Take(ReadOnlyMemory<byte> data, ref int position, ulong length)
    {
        if (length > (ulong)(data.Length - position))
        {
            throw new InvalidDataException("The message ends too early.");
        }

        var result = data.Slice(position, (int)length);
        position += (int)length;
        return result;
    }

    private static ulong ReadVarint(ReadOnlySpan<byte> data, ref int position)
    {
        ulong result = 0;
        for (var shift = 0; shift < 64; shift += 7)
        {
            if (position >= data.Length)
            {
                throw new InvalidDataException("The message ends too early.");
            }

            var next = data[position++];
            result |= (ulong)(next & 0x7F) << shift;
            if (next < 0x80)
            {
                return result;
            }
        }

        throw new InvalidDataException("A number is too long.");
    }

    private readonly record struct WireValue(ulong Number, ReadOnlyMemory<byte> Bytes);
}

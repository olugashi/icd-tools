using Icd.Core.Model;
using Icd.Core.Proto;

namespace Icd.Core.Documents;

/// <summary>A message that is sent on its own, with everything that it contains.</summary>
/// <param name="Facts">How the message is sent, such as its sender.</param>
public sealed record DocumentMessage(
    string Name, string Package, string Comment, bool Deprecated, IReadOnlyList<DocumentFact> Facts, IReadOnlyList<DocumentField> Fields)
{
    /// <summary>Identifies the message inside a document.</summary>
    public string Id => $"t-{Package}-{Name}".Replace('.', '-');
}

public sealed record DocumentFact(string Label, string Value);

/// <param name="Kind">A scalar type, or <c>struct</c>, <c>enum</c> or <c>map</c>.</param>
/// <param name="TypeName">The name of the structure or enum, or the types of a map.</param>
/// <param name="Marks">Short words, such as <c>LIST</c>.</param>
/// <param name="Lines">The description, and facts such as the unit.</param>
public sealed record DocumentField(
    string Name, string Kind, string TypeName, IReadOnlyList<string> Marks, IReadOnlyList<string> Lines,
    IReadOnlyList<string> EnumValues, IReadOnlyList<DocumentField> Children);

/// <summary>Replaces the type of each field by its content, so that a reader sees a whole message in one place.</summary>
internal sealed class MessageTree
{
    private readonly Dictionary<string, IcdMessage> _messages = [];
    private readonly Dictionary<string, IcdEnum> _enums = [];

    public MessageTree(IEnumerable<IcdModule> modules)
    {
        foreach (var module in modules)
        {
            Add(module.Package, module.Messages, module.Enums);
        }
    }

    public IReadOnlyList<DocumentMessage> MessagesOf(IcdModule module) => [.. Sent(module.Package, module.Messages)];

    private IEnumerable<DocumentMessage> Sent(string scope, IEnumerable<IcdMessage> messages)
    {
        foreach (var message in messages)
        {
            var name = $"{scope}.{message.Name}";
            if (message.Info is { } info)
            {
                yield return new DocumentMessage(message.Name, scope, message.Comment, message.Deprecated, Facts(info), Fields(message, [name]));
            }

            foreach (var nested in Sent(name, message.Messages))
            {
                yield return nested;
            }
        }
    }

    private static List<DocumentFact> Facts(MessageInfo info) =>
    [
        .. new DocumentFact[]
        {
            new("Sender", info.Source),
            new("Receiver", info.Target),
            new("Messages per second", Text.Number(info.RateHz)),
            new("Exchange", info.Exchange),
            new("Routing key", info.RoutingKey),
        }.Where(f => f.Value != ""),
    ];

    /// <param name="path">The full names of the messages around the fields.</param>
    private List<DocumentField> Fields(IcdMessage message, IReadOnlyList<string> path) => [.. message.Fields.Select(f => Field(f, path))];

    private DocumentField Field(IcdField field, IReadOnlyList<string> path)
    {
        var structure = _messages.GetValueOrDefault(field.Type);
        var item = _enums.GetValueOrDefault(field.Type);
        var shortName = field.Type[(field.Type.LastIndexOf('.') + 1)..];
        var recursive = structure is not null && path.Contains(field.Type);
        var isMap = field.Cardinality == Cardinality.Map;

        List<string> marks = [];
        AddIf(marks, field.Cardinality == Cardinality.List, "LIST");
        AddIf(marks, field.Cardinality == Cardinality.Optional, "OPTIONAL");
        AddIf(marks, field.Deprecated, "OUTDATED");

        List<string> lines = [];
        AddIf(lines, field.Comment != "", field.Comment);
        AddIf(lines, field.Unit != "", $"Unit: {field.Unit}");
        AddIf(lines, field.Min is not null, $"Minimum: {Text.Number(field.Min)}");
        AddIf(lines, field.Max is not null, $"Maximum: {Text.Number(field.Max)}");
        AddIf(lines, field.Group is not null, $"Only one field of the choice \"{field.Group}\" is set.");
        AddIf(lines, recursive, $"Contains {shortName} again, as described above.");

        return new DocumentField(
            field.Name,
            isMap ? "map" : structure is not null ? "struct" : item is not null ? "enum" : ScalarTypes.IsScalar(field.Type) ? field.Type : "struct",
            isMap ? $"{field.KeyType} to {shortName}" : ScalarTypes.IsScalar(field.Type) ? "" : shortName,
            marks, lines,
            [.. (item?.Values ?? []).Select(EnumValue)],
            structure is null || recursive ? [] : Fields(structure, [.. path, field.Type]));
    }

    private static string EnumValue(IcdEnumValue value) =>
        $"{value.Name} = {value.Number}{(value.Deprecated ? " (outdated)" : "")}{(value.Comment == "" ? "" : $": {value.Comment}")}";

    private static void AddIf(List<string> list, bool condition, string text)
    {
        if (condition)
        {
            list.Add(text);
        }
    }

    private void Add(string scope, IEnumerable<IcdMessage> messages, IEnumerable<IcdEnum> enums)
    {
        foreach (var item in enums)
        {
            _enums[$"{scope}.{item.Name}"] = item;
        }

        foreach (var message in messages)
        {
            var name = $"{scope}.{message.Name}";
            _messages[name] = message;
            Add(name, message.Messages, message.Enums);
        }
    }
}

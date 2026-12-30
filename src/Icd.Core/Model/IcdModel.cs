using System.Text.Json;

namespace Icd.Core.Model;

/// <summary>An editable copy of a project: its name and all its modules.</summary>
public sealed record IcdDraft(string Name, IReadOnlyList<IcdModule> Modules);

/// <summary>One module, stored as one <c>.proto</c> file.</summary>
public sealed record IcdModule
{
    public required string Name { get; init; }

    /// <summary>Path relative to <c>icd.json</c>, such as <c>proto/common/v1/common.proto</c>.</summary>
    public required string Path { get; init; }

    public string? Owner { get; init; }
    public required string Package { get; init; }

    /// <summary>Comment at the top of the file, such as a license.</summary>
    public string Header { get; init; } = "";

    public string Comment { get; init; } = "";
    public IReadOnlyList<FileOption> Options { get; init; } = [];
    public IReadOnlyList<IcdMessage> Messages { get; init; } = [];
    public IReadOnlyList<IcdEnum> Enums { get; init; } = [];

    /// <summary>All messages of the module, including nested ones.</summary>
    public IEnumerable<IcdMessage> AllMessages() => Messages.SelectMany(m => m.WithNested());
}

/// <summary>A standard file option, such as <c>csharp_namespace</c>.</summary>
/// <param name="Value">The value as text. Boolean options use <c>true</c> or <c>false</c>.</param>
public sealed record FileOption(string Name, string Value);

public sealed record IcdMessage
{
    public required string Name { get; init; }
    public string Comment { get; init; } = "";
    public bool Deprecated { get; init; }

    /// <summary>
    /// How the message is sent, or null for a structure. A structure is only a part of other messages.
    /// </summary>
    public MessageInfo? Info { get; init; }

    public IReadOnlyList<IcdField> Fields { get; init; } = [];

    /// <summary>The <c>oneof</c> groups that the fields refer to by name.</summary>
    public IReadOnlyList<FieldGroup> Groups { get; init; } = [];

    public IReadOnlyList<IcdMessage> Messages { get; init; } = [];
    public IReadOnlyList<IcdEnum> Enums { get; init; } = [];
    public Reserved Reserved { get; init; } = new();

    internal IEnumerable<IcdMessage> WithNested() => Messages.SelectMany(m => m.WithNested()).Prepend(this);
}

/// <summary>ICD metadata of a message that is sent on its own.</summary>
public sealed record MessageInfo
{
    public string Source { get; init; } = "";
    public string Target { get; init; } = "";
    public double? RateHz { get; init; }
    public string Exchange { get; init; } = "";
    public string RoutingKey { get; init; } = "";
}

public sealed record FieldGroup(string Name, string Comment = "");

public enum Cardinality
{
    Single,
    Optional,
    List,
    Map,
}

public sealed record IcdField
{
    public required string Name { get; init; }

    /// <summary>The field number, or null if the tool has not assigned one yet.</summary>
    public int? Number { get; init; }

    /// <summary>A scalar type, or the full name of a message or enum. For a map, the type of its values.</summary>
    public required string Type { get; init; }

    public Cardinality Cardinality { get; init; }

    /// <summary>The key type of a map.</summary>
    public string? KeyType { get; init; }

    /// <summary>The name of the <c>oneof</c> group that contains the field.</summary>
    public string? Group { get; init; }

    public string Comment { get; init; } = "";
    public bool Deprecated { get; init; }
    public string Unit { get; init; } = "";
    public double? Min { get; init; }
    public double? Max { get; init; }
}

public sealed record IcdEnum
{
    public required string Name { get; init; }
    public string Comment { get; init; } = "";
    public bool Deprecated { get; init; }
    public IReadOnlyList<IcdEnumValue> Values { get; init; } = [];
    public Reserved Reserved { get; init; } = new();
}

public sealed record IcdEnumValue
{
    public required string Name { get; init; }
    public int? Number { get; init; }
    public string Comment { get; init; } = "";
    public bool Deprecated { get; init; }
}

/// <summary>Numbers and names that must not be used again.</summary>
public sealed record Reserved
{
    public IReadOnlyList<NumberRange> Numbers { get; init; } = [];
    public IReadOnlyList<string> Names { get; init; } = [];

    public bool Contains(int number) => Numbers.Any(r => r.From <= number && number <= r.To);
}

/// <summary>A range of numbers that includes both ends.</summary>
public sealed record NumberRange(int From, int To);

/// <summary>Compares models by content. Records compare lists by reference, so they cannot be used for this.</summary>
public static class ModelComparer
{
    public static bool SameContent<T>(T left, T right) =>
        JsonSerializer.Serialize(left) == JsonSerializer.Serialize(right);
}

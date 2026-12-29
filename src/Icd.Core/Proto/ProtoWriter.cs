using System.Globalization;
using System.Text;
using Icd.Core.Model;

namespace Icd.Core.Proto;

/// <summary>Writes modules as <c>.proto</c> text. The same model always gives the same text.</summary>
public static class ProtoWriter
{
    public const string OptionsImport = "icd/v1/options.proto";
    private const int MaxFieldNumber = 536870911;

    /// <summary>The content of <c>options.proto</c>, which defines the ICD metadata.</summary>
    public static string OptionsFile { get; } = ReadOptionsFile();

    public static string Write(IcdModule module, TypeIndex types)
    {
        var output = new Output();
        if (module.Header != "")
        {
            output.Comment(module.Header);
            output.Line();
        }

        output.Line("syntax = \"proto3\";");
        output.Line();
        output.Comment(module.Comment);
        output.Line($"package {module.Package};");

        var imports = Imports(module, types);
        if (imports.Count > 0)
        {
            output.Line();
            foreach (var import in imports)
            {
                output.Line($"import {Quote(import)};");
            }
        }

        if (module.Options.Count > 0)
        {
            output.Line();
            foreach (var option in module.Options)
            {
                output.Line($"option {option.Name} = {(FileOptions.IsBoolean(option.Name) ? option.Value : Quote(option.Value))};");
            }
        }

        foreach (var message in module.Messages)
        {
            output.Line();
            WriteMessage(output, message, module.Package, module.Package, types);
        }

        foreach (var item in module.Enums)
        {
            output.Line();
            WriteEnum(output, item);
        }

        return output.ToString();
    }

    /// <summary>The files that a module needs, sorted by path.</summary>
    public static IReadOnlyList<string> Imports(IcdModule module, TypeIndex types)
    {
        var own = TypeIndex.ImportPath(module.Path);
        var result = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var message in AllMessages(module.Messages))
        {
            if (message.Info is not null)
            {
                result.Add(OptionsImport);
            }

            foreach (var field in message.Fields)
            {
                if (HasInfo(field))
                {
                    result.Add(OptionsImport);
                }

                if (types.Find(field.Type) is { } type && type.File != own)
                {
                    result.Add(type.File);
                }
            }
        }

        return [.. result];
    }

    internal static IEnumerable<IcdMessage> AllMessages(IEnumerable<IcdMessage> messages) =>
        messages.SelectMany(m => AllMessages(m.Messages).Prepend(m));

    private static bool HasInfo(IcdField field) => field.Unit != "" || field.Min is not null || field.Max is not null;

    private static void WriteMessage(Output output, IcdMessage message, string package, string scope, TypeIndex types)
    {
        output.Comment(message.Comment);
        output.Open($"message {message.Name}");
        var options = message.Deprecated || message.Info is not null;
        if (message.Deprecated)
        {
            output.Line("option deprecated = true;");
        }

        if (message.Info is { } info)
        {
            WriteInfo(output, info);
        }

        output.Separate(options);
        output.Separate(WriteReserved(output, message.Reserved, MaxFieldNumber));

        var name = $"{scope}.{message.Name}";
        for (var i = 0; i < message.Fields.Count; i++)
        {
            if (message.Fields[i].Group is not { } group)
            {
                WriteField(output, message.Fields[i], package, name, types);
                continue;
            }

            output.Comment(message.Groups.FirstOrDefault(g => g.Name == group)?.Comment ?? "");
            output.Open($"oneof {group}");
            for (; i < message.Fields.Count && message.Fields[i].Group == group; i++)
            {
                WriteField(output, message.Fields[i], package, name, types);
            }

            i--;
            output.Close();
        }

        output.Separate(message.Fields.Count > 0);
        foreach (var item in message.Enums)
        {
            WriteEnum(output, item);
            output.Separate(true);
        }

        foreach (var nested in message.Messages)
        {
            WriteMessage(output, nested, package, name, types);
            output.Separate(true);
        }

        output.Close();
    }

    private static void WriteInfo(Output output, MessageInfo info)
    {
        // The option itself marks a message that is sent, so it is written even if it is empty.
        if (info == new MessageInfo())
        {
            output.Line("option (icd.v1.message) = {};");
            return;
        }

        output.Open("option (icd.v1.message) =");
        if (info.Source != "")
        {
            output.Line($"source: {Quote(info.Source)}");
        }

        if (info.Target != "")
        {
            output.Line($"target: {Quote(info.Target)}");
        }

        if (info.RateHz is { } rate)
        {
            output.Line($"rate_hz: {Number(rate)}");
        }

        var transport = new List<string>();
        if (info.Exchange != "")
        {
            transport.Add($"exchange: {Quote(info.Exchange)}");
        }

        if (info.RoutingKey != "")
        {
            transport.Add($"routing_key: {Quote(info.RoutingKey)}");
        }

        if (transport.Count > 0)
        {
            output.Line($"transport: {{ {string.Join(' ', transport)} }}");
        }

        output.Close(";");
    }

    private static void WriteField(Output output, IcdField field, string package, string scope, TypeIndex types)
    {
        var type = types.Reference(field.Type, package, scope);
        type = field.Cardinality switch
        {
            Cardinality.Optional => $"optional {type}",
            Cardinality.List => $"repeated {type}",
            Cardinality.Map => $"map<{field.KeyType}, {type}>",
            _ => type,
        };

        var options = new List<string>();
        if (field.Deprecated)
        {
            options.Add("deprecated = true");
        }

        if (HasInfo(field))
        {
            var info = new List<string>();
            if (field.Unit != "")
            {
                info.Add($"unit: {Quote(field.Unit)}");
            }

            if (field.Min is { } min)
            {
                info.Add($"min: {Number(min)}");
            }

            if (field.Max is { } max)
            {
                info.Add($"max: {Number(max)}");
            }

            options.Add($"(icd.v1.field) = {{ {string.Join(' ', info)} }}");
        }

        output.Comment(field.Comment);
        output.Line($"{type} {field.Name} = {field.Number ?? 0}{Brackets(options)};");
    }

    private static void WriteEnum(Output output, IcdEnum item)
    {
        output.Comment(item.Comment);
        output.Open($"enum {item.Name}");
        if (item.Deprecated)
        {
            output.Line("option deprecated = true;");
            output.Separate(true);
        }

        output.Separate(WriteReserved(output, item.Reserved, int.MaxValue));
        foreach (var value in item.Values)
        {
            output.Comment(value.Comment);
            output.Line($"{value.Name} = {value.Number ?? 0}{Brackets(value.Deprecated ? ["deprecated = true"] : [])};");
        }

        output.Close();
    }

    private static bool WriteReserved(Output output, Reserved reserved, int max)
    {
        if (reserved.Numbers.Count > 0)
        {
            var ranges = reserved.Numbers.Select(r =>
                r.From == r.To ? $"{r.From}" : $"{r.From} to {(r.To == max ? "max" : $"{r.To}")}");
            output.Line($"reserved {string.Join(", ", ranges)};");
        }

        if (reserved.Names.Count > 0)
        {
            output.Line($"reserved {string.Join(", ", reserved.Names.Select(Quote))};");
        }

        return reserved.Numbers.Count > 0 || reserved.Names.Count > 0;
    }

    private static string Brackets(IReadOnlyCollection<string> options) =>
        options.Count == 0 ? "" : $" [{string.Join(", ", options)}]";

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        foreach (var c in value)
        {
            result.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                < ' ' or '\u007f' => $"\\{Convert.ToString(c, 8).PadLeft(3, '0')}",
                _ => c.ToString(),
            });
        }

        return result.Append('"').ToString();
    }

    private static string ReadOptionsFile()
    {
        using var stream = typeof(ProtoWriter).Assembly.GetManifestResourceStream("options.proto")!;
        return new StreamReader(stream).ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>Builds indented text. A separator is written only if more content follows in the block.</summary>
    private sealed class Output
    {
        private readonly StringBuilder _text = new();
        private int _depth;
        private bool _separate;

        public void Line(string text = "")
        {
            if (_separate)
            {
                _text.Append('\n');
                _separate = false;
            }

            if (text != "")
            {
                _text.Append(' ', _depth * 2).Append(text);
            }

            _text.Append('\n');
        }

        public void Comment(string comment)
        {
            if (comment == "")
            {
                return;
            }

            foreach (var line in comment.Split('\n'))
            {
                Line(line == "" ? "//" : $"// {line}");
            }
        }

        public void Open(string text)
        {
            Line(text + " {");
            _depth++;
        }

        public void Close(string suffix = "")
        {
            _separate = false;
            _depth--;
            Line("}" + suffix);
        }

        public void Separate(bool condition) => _separate |= condition;

        public override string ToString() => _text.ToString();
    }
}

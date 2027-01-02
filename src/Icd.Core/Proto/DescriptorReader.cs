using Icd.Core.Model;

namespace Icd.Core.Proto;

/// <summary>The modules read from a descriptor set. If there is an error, the modules must not be saved.</summary>
public sealed record ReadResult(IReadOnlyList<IcdModule> Modules, IReadOnlyList<Issue> Errors, IReadOnlyList<Issue> Warnings);

/// <summary>
/// Converts a <c>FileDescriptorSet</c> into modules. Anything the model cannot represent is reported, never dropped silently.
/// The numbers in this file are field numbers from <c>google/protobuf/descriptor.proto</c>.
/// </summary>
public static class DescriptorReader
{
    /// <summary>Extension that <c>buf</c> adds to each file. It has no meaning for the ICD.</summary>
    /// <summary>A module has details of a system from an earlier version, such as a sender. They are not read, and the next save removes them.</summary>
    public const string SystemDetailsRemoved = "proto.system_details_removed";

    private const int BufFileExtension = 8042;

    public static ReadResult Read(ReadOnlyMemory<byte> descriptorSet)
    {
        List<IcdModule> modules = [];
        List<Issue> errors = [], warnings = [];
        try
        {
            foreach (var file in WireMessage.Parse(descriptorSet).Messages(1))
            {
                var name = file.String(1);
                if (name != OptionsProto.ImportPath && !name.StartsWith("google/protobuf/", StringComparison.Ordinal))
                {
                    modules.Add(new FileReader(file, name, errors, warnings).Read());
                }
            }
        }
        catch (Exception e) when (e is InvalidDataException or OverflowException)
        {
            errors.Add(new Issue("proto.invalid_descriptor", "", e.Message));
            return new ReadResult([], errors, warnings);
        }

        var types = new TypeIndex(modules);
        foreach (var module in modules)
        {
            CheckTypes(module, types, errors);
        }

        return new ReadResult(modules, errors, warnings);
    }

    private static void CheckTypes(IcdModule module, TypeIndex types, List<Issue> errors)
    {
        foreach (var type in module.AllMessages().SelectMany(m => m.Fields).Select(f => f.Type).Distinct())
        {
            if (!ScalarTypes.IsScalar(type) && types.FileOf(type) is null)
            {
                errors.Add(new Issue("proto.unsupported", module.Path, type));
            }
        }
    }

    private sealed class FileReader(WireMessage file, string name, List<Issue> errors, List<Issue> warnings)
    {
        private readonly Dictionary<string, Location> _locations = [];

        public IcdModule Read()
        {
            foreach (var location in file.Message(9).Messages(1))
            {
                // A path can occur more than once, for example for an option. Keep every comment.
                var key = string.Join(',', location.Ints(1));
                var next = new Location(
                    location.Ints(2).FirstOrDefault() + 1, location.String(3), location.String(4), [.. location.Strings(6)]);
                _locations[key] = _locations.TryGetValue(key, out var first)
                    ? first with { Leading = first.Leading + next.Leading, Trailing = first.Trailing + next.Trailing, Detached = [.. first.Detached, .. next.Detached] }
                    : next;
            }

            Expect(file, "", 1, 2, 3, 4, 5, 8, 9, 12, BufFileExtension);
            if (file.String(12) != "proto3")
            {
                Unsupported("syntax", "12");
            }

            var header = Header();
            var module = new IcdModule
            {
                Name = Path.GetFileNameWithoutExtension(name),
                Path = "proto/" + name,
                Package = file.String(2),
                Header = header,
                Comment = Comment("2"),
                Options = ReadOptions(),
                Messages = [.. file.Messages(4).Select((m, i) => ReadMessage(m, $"4,{i}"))],
                Enums = [.. file.Messages(5).Select((e, i) => ReadEnum(e, $"5,{i}"))],
            };

            ReportLostComments();
            return module;
        }

        private string Header()
        {
            if (!_locations.TryGetValue("12", out var location))
            {
                return "";
            }

            _locations["12"] = location with { Leading = "", Trailing = "", Detached = [] };
            return Text.CleanComment(string.Join("\n\n",
                location.Detached.Append(location.Leading).Append(location.Trailing).Select(Text.FromSource).Where(c => c != "")));
        }

        private List<FileOption> ReadOptions()
        {
            var options = file.Message(8);
            Expect(options, "8", [.. FileOptions.Known.Keys]);
            return [.. FileOptions.Known.Where(o => options.Has(o.Key)).Select(o => new FileOption(
                o.Value, FileOptions.IsBoolean(o.Value) ? (options.Bool(o.Key) ? "true" : "false") : options.String(o.Key)))];
        }

        private IcdMessage ReadMessage(WireMessage source, string path)
        {
            Expect(source, path, 1, 2, 3, 4, 7, 8, 9, 10);
            var options = source.Message(7);
            Expect(options, path, 3, 7, OptionsProto.ExtensionNumber);

            var nested = source.Messages(3).ToList();
            var maps = nested.Where(m => m.Message(7).Bool(7)).ToDictionary(m => m.String(1));
            var groups = source.Messages(8).ToList();
            foreach (var group in groups)
            {
                Expect(group, path, 1);
            }

            var fields = source.Messages(2).Select((f, i) => ReadField(f, $"{path},2,{i}", groups, maps)).ToList();
            CheckMessageOption(options.Message(OptionsProto.ExtensionNumber), path);
            return new IcdMessage
            {
                Name = source.String(1),
                Comment = Comment(path),
                Deprecated = options.Bool(3),
                Sent = options.Has(OptionsProto.ExtensionNumber),
                Fields = fields,
                Groups = [.. groups.Select((g, i) => (Name: g.String(1), Path: $"{path},8,{i}"))
                    .Where(g => fields.Any(f => f.Group == g.Name))
                    .Select(g => new FieldGroup(g.Name, Comment(g.Path)))],
                Messages = [.. nested.Select((m, i) => (Message: m, Path: $"{path},3,{i}"))
                    .Where(m => !m.Message.Message(7).Bool(7)).Select(m => ReadMessage(m.Message, m.Path))],
                Enums = [.. source.Messages(4).Select((e, i) => ReadEnum(e, $"{path},4,{i}"))],
                Reserved = new Reserved
                {
                    // The end of a message range is exclusive.
                    Numbers = [.. source.Messages(9).Select(r => new NumberRange(r.Int(1), r.Int(2) - 1)).OrderBy(r => r.From)],
                    Names = [.. source.Strings(10)],
                },
            };
        }

        /// <summary>The option only marks a message that is sent. Earlier versions also stored details in it.</summary>
        private void CheckMessageOption(WireMessage option, string path)
        {
            Expect(option, path, 1, 2, 3, 4);
            var location = $"proto/{name}";
            if (new[] { 1, 2, 3, 4 }.Any(option.Has) && warnings.All(w => w.Code != SystemDetailsRemoved || w.Location != location))
            {
                warnings.Add(new Issue(SystemDetailsRemoved, location));
            }
        }

        private IcdField ReadField(WireMessage source, string path, List<WireMessage> groups, Dictionary<string, WireMessage> maps)
        {
            Expect(source, path, 1, 3, 4, 5, 6, 8, 9, 10, 17);
            var options = source.Message(8);
            Expect(options, path, 3, OptionsProto.ExtensionNumber);
            var info = options.Message(OptionsProto.ExtensionNumber);
            Expect(info, path, 1, 2, 3);

            var fieldName = source.String(1);
            if (source.Has(10) && source.String(10) != Text.JsonName(fieldName))
            {
                Unsupported("json_name", path);
            }

            var optional = source.Bool(17);
            var cardinality = optional ? Cardinality.Optional : source.Int(4) == 3 ? Cardinality.List : Cardinality.Single;
            string? keyType = null;
            var typeSource = source;
            if (cardinality == Cardinality.List && maps.TryGetValue(source.String(6).Split('.')[^1], out var map))
            {
                cardinality = Cardinality.Map;
                var entry = map.Messages(2).ToList();
                keyType = ReadType(entry[0], path);
                typeSource = entry[1];
            }

            return new IcdField
            {
                Name = fieldName,
                Number = source.Int(3),
                Type = ReadType(typeSource, path),
                Cardinality = cardinality,
                KeyType = keyType,
                Group = source.Has(9) && !optional ? groups[source.Int(9)].String(1) : null,
                Comment = Comment(path),
                Deprecated = options.Bool(3),
                Unit = info.String(1),
                Min = info.Double(2),
                Max = info.Double(3),
            };
        }

        private string ReadType(WireMessage field, string path)
        {
            if (field.Has(6))
            {
                return field.String(6).TrimStart('.');
            }

            if (ScalarTypes.ByNumber.TryGetValue(field.Int(5), out var type))
            {
                return type;
            }

            Unsupported("group", path);
            return "";
        }

        private IcdEnum ReadEnum(WireMessage source, string path)
        {
            Expect(source, path, 1, 2, 3, 4, 5);
            Expect(source.Message(3), path, 3);
            return new IcdEnum
            {
                Name = source.String(1),
                Comment = Comment(path),
                Deprecated = source.Message(3).Bool(3),
                Values = [.. source.Messages(2).Select((v, i) => ReadValue(v, $"{path},2,{i}"))],
                Reserved = new Reserved
                {
                    Numbers = [.. source.Messages(4).Select(r => new NumberRange(r.Int(1), r.Int(2))).OrderBy(r => r.From)],
                    Names = [.. source.Strings(5)],
                },
            };
        }

        private IcdEnumValue ReadValue(WireMessage source, string path)
        {
            Expect(source, path, 1, 2, 3);
            Expect(source.Message(3), path, 1);
            return new IcdEnumValue
            {
                Name = source.String(1),
                Number = source.Int(2),
                Comment = Comment(path),
                Deprecated = source.Message(3).Bool(1),
            };
        }

        private string Comment(string path)
        {
            if (!_locations.TryGetValue(path, out var location))
            {
                return "";
            }

            _locations[path] = location with { Leading = "", Trailing = "" };
            return Text.CleanComment(Text.FromSource(location.Leading) + "\n" + Text.FromSource(location.Trailing));
        }

        private void ReportLostComments()
        {
            foreach (var location in _locations.Values.OrderBy(l => l.Line))
            {
                if (location.Leading != "" || location.Trailing != "" || location.Detached.Length > 0)
                {
                    warnings.Add(new Issue("proto.comment_lost", $"proto/{name}:{location.Line}"));
                }
            }
        }

        private void Expect(WireMessage message, string path, params int[] known)
        {
            foreach (var number in message.Numbers.Except(known))
            {
                Unsupported(Describe(message == file, number), path);
            }
        }

        private static string Describe(bool isFile, int number) => (isFile, number) switch
        {
            (true, 6) => "service",
            (true, 7) => "extend",
            (true, 10) => "import public",
            (true, 11) => "import weak",
            _ => $"option or feature {number}",
        };

        private void Unsupported(string construct, string path)
        {
            var line = _locations.TryGetValue(path, out var location) ? $":{location.Line}" : "";
            errors.Add(new Issue("proto.unsupported", $"proto/{name}{line}", construct));
        }

        private sealed record Location(int Line, string Leading, string Trailing, string[] Detached);
    }
}

using System.Text.RegularExpressions;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Proto;

namespace Icd.Core.Rules;

public sealed record ValidationResult(IReadOnlyList<Issue> Errors, IReadOnlyList<Issue> Warnings);

/// <summary>
/// Checks a normalized draft. The location of an issue is a path into the draft,
/// such as <c>modules/0/messages/1/fields/2/name</c>.
/// </summary>
public static partial class Validator
{
    public const int MaxFieldNumber = 536870911;

    public static ValidationResult Validate(IcdDraft draft)
    {
        var run = new Run(new TypeIndex(draft.Modules));
        run.Project(draft);
        return new ValidationResult(run.Errors, run.Warnings);
    }

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)*\z")]
    private static partial Regex Package();

    [GeneratedRegex(@"\A[A-Z][A-Za-z0-9]*\z")]
    private static partial Regex TypeStyle();

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex FieldStyle();

    [GeneratedRegex(@"\A[A-Z][A-Z0-9_]*\z")]
    private static partial Regex ValueStyle();

    private sealed class Run(TypeIndex types)
    {
        /// <summary>Names that are already used, by scope. Enum values belong to the scope around their enum.</summary>
        private readonly HashSet<string> _names = [];

        public List<Issue> Errors { get; } = [];

        public List<Issue> Warnings { get; } = [];

        public void Project(IcdDraft draft)
        {
            if (string.IsNullOrWhiteSpace(draft.Name))
            {
                Error("name.required", "name");
            }

            for (var i = 0; i < draft.Modules.Count; i++)
            {
                var module = draft.Modules[i];
                var at = $"modules/{i}";
                var others = draft.Modules.Take(i).ToList();
                if (!ProjectLoader.IsModuleName(module.Name))
                {
                    Error("module.name_invalid", $"{at}/name", module.Name);
                }
                else if (others.Any(m => m.Name == module.Name))
                {
                    Error("name.duplicate", $"{at}/name", module.Name);
                }

                if (!ProjectLoader.IsModulePath(module.Path) || module.Path == ProjectLoader.OptionsPath)
                {
                    Error("module.path_invalid", $"{at}/path", module.Path);
                }
                else if (others.Any(m => m.Path == module.Path))
                {
                    Error("name.duplicate", $"{at}/path", module.Path);
                }

                if (!Package().IsMatch(module.Package) || $"{module.Package}.".StartsWith("google.protobuf.", StringComparison.Ordinal)
                    || $"{module.Package}.".StartsWith("icd.v1.", StringComparison.Ordinal))
                {
                    Error("module.package_invalid", $"{at}/package", module.Package);
                }
                else if (others.Any(m => m.Package == module.Package))
                {
                    Error("name.duplicate", $"{at}/package", module.Package);
                }

                Types(module.Messages, module.Enums, module.Package, at);
            }

            Cycles(draft);
        }

        private void Types(IReadOnlyList<IcdMessage> messages, IReadOnlyList<IcdEnum> enums, string scope, string at)
        {
            for (var i = 0; i < messages.Count; i++)
            {
                Message(messages[i], scope, $"{at}/messages/{i}");
            }

            for (var i = 0; i < enums.Count; i++)
            {
                Enum(enums[i], scope, $"{at}/enums/{i}");
            }
        }

        private void Message(IcdMessage message, string parent, string at)
        {
            Name(message.Name, parent, $"{at}/name", TypeStyle());
            if (message.Info?.RateHz is { } rate && !(double.IsFinite(rate) && rate >= 0))
            {
                Error("message.rate_invalid", $"{at}/info/rateHz");
            }

            if (message.Info is { } info && (info.Source == "" || info.Target == "" || (info.Exchange == "" && info.RoutingKey == "")))
            {
                Warning("message.details_missing", $"{at}/info");
            }

            var scope = $"{parent}.{message.Name}";
            var numbers = new HashSet<int>();
            var jsonNames = new Dictionary<string, string>();
            for (var i = 0; i < message.Groups.Count; i++)
            {
                var member = message.Fields.ToList().FindIndex(f => f.Group == message.Groups[i].Name);
                Name(message.Groups[i].Name, scope, $"{at}/fields/{member}/group", FieldStyle());
            }

            for (var i = 0; i < message.Fields.Count; i++)
            {
                var field = message.Fields[i];
                var here = $"{at}/fields/{i}";
                if (Name(field.Name, scope, $"{here}/name", FieldStyle())
                    && !jsonNames.TryAdd(Text.JsonName(field.Name), field.Name))
                {
                    Error("name.too_similar", $"{here}/name", field.Name, jsonNames[Text.JsonName(field.Name)]);
                }

                Number(field.Number, message.Reserved, numbers, $"{here}/number");
                if (field.Number is < 1 or > MaxFieldNumber or (>= 19000 and <= 19999))
                {
                    Error("number.not_allowed", $"{here}/number", $"{field.Number}");
                }

                if (message.Reserved.Names.Contains(field.Name))
                {
                    Error("name.retired", $"{here}/name", field.Name);
                }

                FieldType(field, here);
            }

            ReservedNames(message.Reserved, at);
            Types(message.Messages, message.Enums, scope, at);
        }

        private void FieldType(IcdField field, string at)
        {
            if (field.Type == "")
            {
                Error("type.required", $"{at}/type");
            }
            else if (!ScalarTypes.IsScalar(field.Type) && types.Find(field.Type) is null)
            {
                Error("type.unknown", $"{at}/type", field.Type);
            }

            if (field.Cardinality == Cardinality.Map && !ScalarTypes.IsMapKey(field.KeyType ?? ""))
            {
                Error("type.key_invalid", $"{at}/keyType", field.KeyType ?? "");
            }

            if (field.Min is { } min && !double.IsFinite(min))
            {
                Error("range.invalid", $"{at}/min");
            }

            if (field.Max is { } max && !double.IsFinite(max))
            {
                Error("range.invalid", $"{at}/max");
            }

            if (field.Min > field.Max)
            {
                Error("range.reversed", $"{at}/max");
            }

            if ((field.Min is not null || field.Max is not null) && !ScalarTypes.IsNumeric(field.Type))
            {
                Warning("range.not_numeric", $"{at}/{(field.Min is not null ? "min" : "max")}", field.Type);
            }
        }

        private void Enum(IcdEnum item, string parent, string at)
        {
            Name(item.Name, parent, $"{at}/name", TypeStyle());
            var numbers = new HashSet<int>();
            for (var i = 0; i < item.Values.Count; i++)
            {
                var value = item.Values[i];
                var here = $"{at}/values/{i}";
                Name(value.Name, parent, $"{here}/name", ValueStyle());
                Number(value.Number, item.Reserved, numbers, $"{here}/number");
                if (item.Reserved.Names.Contains(value.Name))
                {
                    Error("name.retired", $"{here}/name", value.Name);
                }
            }

            if (item.Values.Count > 0 && item.Values[0].Number != 0)
            {
                Error("enum.first_not_zero", $"{at}/values/0/number");
            }
            else if (item.Values.Count > 0 && !item.Values[0].Name.EndsWith("_UNSPECIFIED", StringComparison.Ordinal))
            {
                Warning("enum.zero_has_meaning", $"{at}/values/0/name", item.Values[0].Name);
            }

            ReservedNames(item.Reserved, at);
        }

        private bool Name(string name, string scope, string at, Regex style)
        {
            if (name == "")
            {
                Error("name.required", at);
                return false;
            }

            if (!Identifier().IsMatch(name))
            {
                Error("name.invalid", at, name);
                return false;
            }

            if (!_names.Add($"{scope}.{name}"))
            {
                Error("name.duplicate", at, name);
                return false;
            }

            if (!style.IsMatch(name))
            {
                Warning("name.style", at, name);
            }

            return true;
        }

        private void Number(int? number, Reserved reserved, HashSet<int> used, string at)
        {
            if (number is not { } value)
            {
                Error("number.required", at);
            }
            else if (!used.Add(value))
            {
                Error("number.duplicate", at, $"{value}");
            }
            else if (reserved.Contains(value))
            {
                Error("number.retired", at, $"{value}");
            }
        }

        private void ReservedNames(Reserved reserved, string at)
        {
            foreach (var name in reserved.Names.Where(n => !Identifier().IsMatch(n)))
            {
                Error("name.invalid", $"{at}/reserved", name);
            }
        }

        private void Cycles(IcdDraft draft)
        {
            var imports = draft.Modules.DistinctBy(m => m.Path).ToDictionary(
                m => TypeIndex.ImportPath(m.Path), m => ProtoWriter.Imports(m, types));
            for (var i = 0; i < draft.Modules.Count; i++)
            {
                var start = TypeIndex.ImportPath(draft.Modules[i].Path);
                var seen = new HashSet<string>();
                var open = new Stack<string>(imports[start]);
                while (open.TryPop(out var file))
                {
                    if (file == start)
                    {
                        Error("module.cycle", $"modules/{i}", draft.Modules[i].Name);
                        break;
                    }

                    if (seen.Add(file) && imports.TryGetValue(file, out var next))
                    {
                        foreach (var import in next)
                        {
                            open.Push(import);
                        }
                    }
                }
            }
        }

        private void Error(string code, string at, params string[] parameters) => Errors.Add(new Issue(code, at, parameters));

        private void Warning(string code, string at, params string[] parameters) => Warnings.Add(new Issue(code, at, parameters));
    }
}

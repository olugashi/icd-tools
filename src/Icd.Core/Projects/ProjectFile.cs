using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Icd.Core.Proto;

namespace Icd.Core.Projects;

/// <summary>The result of reading <c>icd.json</c>. <see cref="Project"/> is null if there is an error.</summary>
public sealed record ProjectReadResult(IcdProject? Project, IReadOnlyList<Issue> Errors);

/// <summary>Reads and writes the content of <c>icd.json</c>. The rules match <c>schemas/icd.schema.json</c>.</summary>
public static partial class ProjectFile
{
    public const string FileName = "icd.json";
    public const int FormatVersion = 1;

    private static readonly string[] ProjectProperties = ["formatVersion", "name", "version", "modules"];
    private static readonly string[] ModuleProperties = ["name", "path", "owner"];

    public static bool IsModuleName(string name) => ModuleNamePattern().IsMatch(name);

    public static bool IsModulePath(string path) => ModulePathPattern().IsMatch(path);

    public static bool IsVersion(string version) => VersionPattern().IsMatch(version);

    public static ProjectReadResult Read(ReadOnlyMemory<byte> json)
    {
        var errors = new List<Issue>();
        try
        {
            // Skip a UTF-8 byte order mark, which some Windows editors add.
            var content = json[(json.Span.StartsWith("\uFEFF"u8) ? 3 : 0)..];
            using var document = JsonDocument.Parse(content, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var project = ReadProject(document.RootElement, errors);
            return new ProjectReadResult(errors.Count == 0 ? project : null, errors);
        }
        catch (JsonException e)
        {
            return new ProjectReadResult(null, [new Issue("project.invalid_json", FileName, $"{(e.LineNumber ?? 0) + 1}", e.Message)]);
        }
    }

    public static string Write(string name, string version, IEnumerable<ModuleEntry> modules)
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", FormatVersion);
            writer.WriteString("name", name);
            writer.WriteString("version", version);
            writer.WriteStartArray("modules");
            foreach (var module in modules)
            {
                writer.WriteStartObject();
                writer.WriteString("name", module.Name);
                writer.WriteString("path", module.Path);
                if (!string.IsNullOrEmpty(module.Owner))
                {
                    writer.WriteString("owner", module.Owner);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static IcdProject ReadProject(JsonElement element, List<Issue> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new Issue("project.invalid_value", FileName));
            return new IcdProject("", "", []);
        }

        // Check the format first: a newer format may legitimately contain unknown properties.
        if (!element.TryGetProperty("formatVersion", out var format))
        {
            errors.Add(new Issue("project.property_missing", "formatVersion"));
        }
        else if (format.ValueKind != JsonValueKind.Number || !format.TryGetInt32(out var number) || number != FormatVersion)
        {
            errors.Add(new Issue("project.format_unsupported", "formatVersion", format.GetRawText(), $"{FormatVersion}"));
            return new IcdProject("", "", []);
        }

        ReportUnknown(element, ProjectProperties, "", errors);
        var name = ReadString(element, "name", "", true, null, errors);
        var version = ReadString(element, "version", "", true, VersionPattern(), errors);
        var modules = new List<ModuleEntry>();

        if (!element.TryGetProperty("modules", out var list))
        {
            errors.Add(new Issue("project.property_missing", "modules"));
        }
        else if (list.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new Issue("project.invalid_value", "modules"));
        }
        else
        {
            var index = 0;
            foreach (var item in list.EnumerateArray())
            {
                var location = $"modules[{index++}]";
                if (item.ValueKind != JsonValueKind.Object)
                {
                    errors.Add(new Issue("project.invalid_value", location));
                    continue;
                }

                ReportUnknown(item, ModuleProperties, location + ".", errors);
                var module = new ModuleEntry(
                    ReadString(item, "name", location + ".", true, ModuleNamePattern(), errors) ?? "",
                    ReadString(item, "path", location + ".", true, ModulePathPattern(), errors) ?? "",
                    ReadString(item, "owner", location + ".", false, null, errors));

                if (module.Path == OptionsProto.ProjectPath)
                {
                    errors.Add(new Issue("project.options_listed", location + ".path"));
                }

                if (module.Name != "" && modules.Any(m => m.Name == module.Name))
                {
                    errors.Add(new Issue("project.duplicate", location + ".name", module.Name));
                }

                if (module.Path != "" && modules.Any(m => m.Path == module.Path))
                {
                    errors.Add(new Issue("project.duplicate", location + ".path", module.Path));
                }

                modules.Add(module);
            }
        }

        return new IcdProject(name ?? "", version ?? "", modules);
    }

    private static string? ReadString(
        JsonElement parent, string property, string prefix, bool required, Regex? pattern, List<Issue> errors)
    {
        if (!parent.TryGetProperty(property, out var element))
        {
            if (required)
            {
                errors.Add(new Issue("project.property_missing", prefix + property));
            }

            return null;
        }

        var value = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        if (value is null || (required && value == "") || (pattern is not null && !pattern.IsMatch(value)))
        {
            errors.Add(new Issue("project.invalid_value", prefix + property, element.GetRawText()));
            return null;
        }

        return value;
    }

    private static void ReportUnknown(JsonElement element, string[] known, string prefix, List<Issue> errors)
    {
        foreach (var property in element.EnumerateObject().Where(p => !known.Contains(p.Name)))
        {
            errors.Add(new Issue("project.property_unknown", prefix + property.Name));
        }
    }

    [GeneratedRegex(@"\A(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex ModuleNamePattern();

    [GeneratedRegex(@"\Aproto/([a-z0-9_]+/)*[a-z0-9_]+\.proto\z")]
    private static partial Regex ModulePathPattern();
}

using System.Text.Json;
using System.Text.RegularExpressions;

namespace Icd.Core.Projects;

/// <summary>Loads and validates <c>icd.json</c>. The rules match <c>schemas/icd.schema.json</c>.</summary>
public static partial class ProjectLoader
{
    public const string FileName = "icd.json";
    public const string OptionsPath = "proto/icd/v1/options.proto";
    public const int FormatVersion = 1;

    private static readonly string[] ProjectProperties = ["formatVersion", "name", "version", "modules"];
    private static readonly string[] ModuleProperties = ["name", "path", "owner"];

    public static bool IsModuleName(string name) => ModuleNamePattern().IsMatch(name);

    public static bool IsModulePath(string path) => ModulePathPattern().IsMatch(path);

    public static bool IsVersion(string version) => VersionPattern().IsMatch(version);

    public static ProjectLoadResult Load(string projectDirectory)
    {
        var root = Path.GetFullPath(projectDirectory);
        var errors = new List<Issue>();
        byte[] json;
        try
        {
            json = File.ReadAllBytes(Path.Combine(root, FileName));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return Failed(new Issue("project.file_missing", FileName));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Failed(new Issue("project.file_unreadable", FileName, e.Message));
        }

        IcdProject project;
        try
        {
            // Skip a UTF-8 byte order mark, which some Windows editors add.
            var content = json.AsMemory(json.AsSpan().StartsWith("\uFEFF"u8) ? 3 : 0);
            using var document = JsonDocument.Parse(content, new JsonDocumentOptions { AllowDuplicateProperties = false });
            project = ReadProject(root, document.RootElement, errors);
        }
        catch (JsonException e)
        {
            return Failed(new Issue("project.invalid_json", FileName, $"{(e.LineNumber ?? 0) + 1}", e.Message));
        }

        if (errors.Count > 0)
        {
            return new ProjectLoadResult(null, errors, []);
        }

        foreach (var module in project.Modules.Where(m => !File.Exists(Path.Combine(root, m.Path))))
        {
            errors.Add(new Issue("project.module_missing", module.Path, module.Name));
        }

        return new ProjectLoadResult(errors.Count == 0 ? project : null, errors, FindUnlisted(project));

        static ProjectLoadResult Failed(Issue issue) => new(null, [issue], []);
    }

    private static IcdProject ReadProject(string root, JsonElement element, List<Issue> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(new Issue("project.invalid_value", FileName));
            return new IcdProject(root, "", "", []);
        }

        // Check the format first: a newer format may legitimately contain unknown properties.
        if (!element.TryGetProperty("formatVersion", out var format))
        {
            errors.Add(new Issue("project.property_missing", "formatVersion"));
        }
        else if (format.ValueKind != JsonValueKind.Number || !format.TryGetInt32(out var number) || number != FormatVersion)
        {
            errors.Add(new Issue("project.format_unsupported", "formatVersion", format.GetRawText(), $"{FormatVersion}"));
            return new IcdProject(root, "", "", []);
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

                if (module.Path == OptionsPath)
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

        return new IcdProject(root, name ?? "", version ?? "", modules);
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

    private static List<Issue> FindUnlisted(IcdProject project)
    {
        var protoDirectory = Path.Combine(project.Directory, "proto");
        if (!Directory.Exists(protoDirectory))
        {
            return [];
        }

        var listed = project.Modules.Select(m => m.Path).Append(OptionsPath).ToHashSet(StringComparer.Ordinal);
        return Directory.EnumerateFiles(protoDirectory, "*.proto", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(project.Directory, file).Replace('\\', '/'))
            .Where(path => !listed.Contains(path))
            .Order(StringComparer.Ordinal)
            .Select(path => new Issue("project.module_unlisted", path))
            .ToList();
    }

    [GeneratedRegex(@"\A(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z")]
    private static partial Regex VersionPattern();

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex ModuleNamePattern();

    [GeneratedRegex(@"\Aproto/([a-z0-9_]+/)*[a-z0-9_]+\.proto\z")]
    private static partial Regex ModulePathPattern();
}

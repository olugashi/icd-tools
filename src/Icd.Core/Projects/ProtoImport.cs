using System.Text;
using System.Text.RegularExpressions;
using Icd.Core.Model;
using Icd.Core.Proto;

namespace Icd.Core.Projects;

/// <summary>A <c>.proto</c> file from outside the project.</summary>
/// <param name="Name">The file name, with or without a folder.</param>
public sealed record ImportFile(string Name, string Content);

/// <param name="Files">The content of the new modules by path.</param>
public sealed record ImportPlan(IReadOnlyList<ModuleEntry> Modules, IReadOnlyDictionary<string, byte[]> Files, IReadOnlyList<Issue> Errors);

/// <summary>
/// Decides where the files of the user belong in the project. The folder follows the package,
/// and the <c>import</c> lines are changed to the new places.
/// </summary>
public static partial class ProtoImport
{
    private const string Root = "proto/";

    public static ImportPlan Plan(IReadOnlyList<ImportFile> files, IReadOnlyList<ModuleEntry> existing)
    {
        var errors = new List<Issue>();
        var modules = new List<ModuleEntry>();
        var placed = new List<(ImportFile File, string Path)>();
        // The project has its own copy of the options.
        foreach (var file in files.Where(f => PackageOf(f) != "icd.v1"))
        {
            var fileName = FileName(file.Name);
            if (PackageOf(file) is not { } package)
            {
                errors.Add(new Issue("import.package_missing", fileName));
                continue;
            }

            var name = ModuleName(fileName);
            var path = $"{Root}{package.Replace('.', '/').ToLowerInvariant()}/{name}.proto";
            if (!ProjectFile.IsModuleName(name) || !ProjectFile.IsModulePath(path))
            {
                errors.Add(new Issue("import.name_invalid", fileName));
            }
            else if (existing.Concat(modules).Any(m => m.Name == name || m.Path == path))
            {
                errors.Add(new Issue("import.name_used", fileName, name));
            }
            else
            {
                modules.Add(new ModuleEntry(name, path, null));
                placed.Add((file, path));
            }
        }

        if (errors.Count == 0 && modules.Count == 0)
        {
            errors.Add(new Issue("import.nothing", ""));
        }

        // Each place that an import line can mean: the modules, and the new files with their old names too.
        var targets = existing.Concat(modules).Select(m => (Name: FileName(m.Path), Path: m.Path[Root.Length..]))
            .Concat(placed.Select(p => (Name: FileName(p.File.Name), Path: p.Path[Root.Length..])))
            .Distinct().ToList();
        var result = new Dictionary<string, byte[]>();
        foreach (var (file, path) in placed)
        {
            var content = ImportLine().Replace(file.Content, line =>
            {
                var target = line.Groups["path"].Value;
                if (target.StartsWith("google/protobuf/", StringComparison.Ordinal) || targets.Any(t => t.Path == target))
                {
                    return line.Value;
                }

                if (FileName(target) == FileName(OptionsProto.ImportPath) && target.EndsWith(OptionsProto.ImportPath, StringComparison.Ordinal))
                {
                    return Replace(line, OptionsProto.ImportPath);
                }

                var found = targets.Where(t => t.Name == FileName(target)).Select(t => t.Path).Distinct().ToList();
                if (found.Count == 1)
                {
                    return Replace(line, found[0]);
                }

                errors.Add(new Issue(found.Count == 0 ? "import.file_missing" : "import.file_ambiguous", FileName(file.Name), target));
                return line.Value;
            });
            result[path] = Encoding.UTF8.GetBytes(content);
        }

        return new ImportPlan(modules, result, errors);
    }

    private static string Replace(Match line, string path) => $"{line.Groups["start"].Value}\"{path}\"";

    private static string? PackageOf(ImportFile file) =>
        PackageLine().Match(file.Content) is { Success: true } match ? match.Groups[1].Value : null;

    private static string FileName(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];

    /// <summary>The name of the module: <c>camera_status</c> for <c>CameraStatus.proto</c>.</summary>
    private static string ModuleName(string fileName)
    {
        var name = fileName.EndsWith(".proto", StringComparison.OrdinalIgnoreCase) ? fileName[..^".proto".Length] : fileName;
        return OtherCharacters().Replace(Text.UpperSnake(name).ToLowerInvariant(), "_").Trim('_');
    }

    [GeneratedRegex(@"^[ \t]*package\s+([\w.]+)\s*;", RegexOptions.Multiline)]
    private static partial Regex PackageLine();

    [GeneratedRegex(@"^(?<start>[ \t]*import\s+(?:public\s+|weak\s+)?)[""'](?<path>[^""'\r\n]+)[""']", RegexOptions.Multiline)]
    private static partial Regex ImportLine();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex OtherCharacters();
}

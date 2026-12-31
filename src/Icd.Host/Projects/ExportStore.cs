using System.Text;
using System.Text.Json;
using Icd.Core;
using Icd.Core.Export;

namespace Icd.Host.Projects;

/// <summary>What an export wrote.</summary>
public sealed record ExportResult(string Folder, string Version, IReadOnlyList<string> Projects);

/// <summary>
/// Writes source projects for other languages into a folder of the user. Each language has its own folder,
/// with a list of the files that belong to proto-icd. Other files in it are never changed.
/// </summary>
public static class ExportStore
{
    /// <summary>Has the first name of the program, so that an export into an existing folder still finds it.</summary>
    public const string ManifestFile = ".icd-tools.json";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, NewLine = "\n" };

    /// <summary>Describes the last published version, or explains why it cannot be exported.</summary>
    public static Outcome<ExportSource> Source(ProjectSnapshot project) =>
        project.Published is null ? Outcome<ExportSource>.Fail(new Issue("export.not_published", ""))
        : ExportNames.From(project.Draft.Name) is not { } names ? Outcome<ExportSource>.Fail(new Issue("export.name_invalid", "", project.Draft.Name))
        : new ExportSource(project.Draft.Name, project.Version, project.Published, names);

    public static Outcome<ExportResult> Export(ProjectSnapshot project, string folder, IReadOnlyList<string> languages)
    {
        var published = Source(project);
        if (published.Value is not { } source)
        {
            return Outcome<ExportResult>.Fail(published.Errors);
        }

        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var modules = Path.Combine(project.Directory, "proto") + Path.DirectorySeparatorChar;
        // The exported files in this folder would look like modules of the project.
        if ((folder + Path.DirectorySeparatorChar).StartsWith(modules, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            return Outcome<ExportResult>.Fail(new Issue("export.folder_in_project", folder));
        }

        var selected = LanguageExport.All.Where(l => languages.Contains(l.Id)).ToList();
        if (selected.Count == 0)
        {
            return Outcome<ExportResult>.Fail(new Issue("export.no_language", ""));
        }

        var transaction = new FileTransaction(folder);
        foreach (var language in selected)
        {
            var target = Path.Combine(folder, language.Id);
            var old = ReadManifest(target);
            if (old is null && Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            {
                return Outcome<ExportResult>.Fail(new Issue("export.folder_in_use", target));
            }

            if (old is not null && old.Project != source.Name)
            {
                return Outcome<ExportResult>.Fail(new Issue("export.other_project", target, old.Project));
            }

            var files = language.Files(source);
            var paths = files.Keys.Order(StringComparer.Ordinal).ToList();
            foreach (var path in paths)
            {
                transaction.Write($"{language.Id}/{path}", Encoding.UTF8.GetBytes(files[path]));
            }

            foreach (var path in (old?.Files ?? []).Except(paths).Where(p => IsInside(target, p)))
            {
                transaction.Delete($"{language.Id}/{path}");
            }

            transaction.Write(
                $"{language.Id}/{ManifestFile}",
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Manifest(source.Name, source.Version, paths), Json) + "\n"));
        }

        transaction.Commit();
        return new ExportResult(folder, source.Version, [.. selected.Select(l => l.Id)]);
    }

    /// <summary>The list can be edited by hand, so it must not lead to a file of another folder.</summary>
    private static bool IsInside(string target, string path) =>
        Path.GetFullPath(Path.Combine(target, path)).StartsWith(target + Path.DirectorySeparatorChar, StringComparison.Ordinal)
        && File.Exists(Path.Combine(target, path));

    private static Manifest? ReadManifest(string target)
    {
        try
        {
            var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(target, ManifestFile)), Json);
            return manifest is { Project: not null, Files: not null } ? manifest : null;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return null;
        }
    }

    private sealed record Manifest(string Project, string Version, IReadOnlyList<string> Files);
}

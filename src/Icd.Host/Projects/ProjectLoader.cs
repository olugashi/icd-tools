using Icd.Core;
using Icd.Core.Projects;
using Icd.Core.Proto;

namespace Icd.Host.Projects;

/// <summary>The result of loading a project. <see cref="Project"/> is null if there is an error.</summary>
public sealed record ProjectLoadResult(IcdProject? Project, IReadOnlyList<Issue> Errors, IReadOnlyList<Issue> Warnings);

/// <summary>Loads <c>icd.json</c> from a folder, and compares its list of modules with the files on disk.</summary>
public static class ProjectLoader
{
    public static ProjectLoadResult Load(string directory)
    {
        byte[] json;
        try
        {
            json = File.ReadAllBytes(Path.Combine(directory, ProjectFile.FileName));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return new ProjectLoadResult(null, [new Issue("project.file_missing", ProjectFile.FileName)], []);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ProjectLoadResult(null, [new Issue("project.file_unreadable", ProjectFile.FileName, e.Message)], []);
        }

        var read = ProjectFile.Read(json);
        if (read.Project is not { } project)
        {
            return new ProjectLoadResult(null, read.Errors, []);
        }

        var missing = project.Modules
            .Where(m => !File.Exists(Path.Combine(directory, m.Path)))
            .Select(m => new Issue("project.module_missing", m.Path, m.Name))
            .ToList();
        return new ProjectLoadResult(missing.Count == 0 ? project : null, missing, FindUnlisted(directory, project));
    }

    private static List<Issue> FindUnlisted(string directory, IcdProject project)
    {
        var protoDirectory = Path.Combine(directory, "proto");
        if (!Directory.Exists(protoDirectory))
        {
            return [];
        }

        var listed = project.Modules.Select(m => m.Path).Append(OptionsProto.ProjectPath).ToHashSet(StringComparer.Ordinal);
        return Directory.EnumerateFiles(protoDirectory, "*.proto", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
            .Where(path => !listed.Contains(path))
            .Order(StringComparer.Ordinal)
            .Select(path => new Issue("project.module_unlisted", path))
            .ToList();
    }
}

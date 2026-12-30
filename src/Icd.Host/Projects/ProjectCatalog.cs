using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Rules;

namespace Icd.Host.Projects;

/// <summary>A project in the list of projects. It is not compiled, so only <c>icd.json</c> was checked.</summary>
/// <param name="Removed">The user removed the project from the list. Its files are still there.</param>
public sealed record ProjectSummary(string Directory, string Folder, string? Name, string? Version, int Modules, IReadOnlyList<Issue> Errors, bool Removed);

/// <param name="Name">The name of the other project.</param>
/// <param name="Changes">The changes from the other project to the draft.</param>
public sealed record ProjectComparison(string Name, string Version, IReadOnlyList<Change> Changes);

/// <summary>The projects on this computer, whether they are open or not.</summary>
public sealed class ProjectCatalog(ProjectStore store, SettingsFile settings)
{
    /// <summary>Selects the folder that contains the projects. Returns null, or the reason why it cannot be used.</summary>
    public Issue? SelectRoot(string path)
    {
        if (Folders.Missing(path, "path") is { } missing)
        {
            return missing;
        }

        settings.Root = Path.GetFullPath(path);
        return null;
    }

    public IReadOnlyList<ProjectSummary> List()
    {
        if (settings.Root is not { } root)
        {
            return [];
        }

        return [.. Folders.FindProjects(root).Select(directory =>
        {
            var loaded = ProjectLoader.Load(directory);
            var folder = Path.GetRelativePath(root, directory);
            return new ProjectSummary(
                directory, folder == "." ? Path.GetFileName(directory) : folder, loaded.Project?.Name, loaded.Project?.Version,
                loaded.Project?.Modules.Count ?? 0, loaded.Errors, settings.IsRemoved(directory));
        })];
    }

    /// <summary>Removes a project from the list, or puts it back. No file of the project changes.</summary>
    public Issue? SetRemoved(string directory, bool removed)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            return new Issue("folder.not_found", "directory", directory);
        }

        settings.SetRemoved(directory, removed);
        return null;
    }

    /// <summary>Creates a project in a folder that contains no project. The folder is created if only it is missing.</summary>
    public async Task<Outcome<ProjectSnapshot>> CreateAsync(string directory, string name, CancellationToken cancellationToken)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("folder.not_found", "directory", directory));
        }

        directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!Directory.Exists(directory) && Folders.Missing(Path.GetDirectoryName(directory) ?? directory, "directory") is { } missing)
        {
            return Outcome<ProjectSnapshot>.Fail(missing);
        }

        return await store.CreateAsync(directory, name, cancellationToken);
    }

    /// <summary>Compares a draft with another project, such as a copy of an older version.</summary>
    public async Task<Outcome<ProjectComparison>> CompareAsync(IcdDraft draft, string directory, CancellationToken cancellationToken)
    {
        if (Folders.Missing(directory, "directory") is { } missing)
        {
            return Outcome<ProjectComparison>.Fail(missing);
        }

        var loaded = await store.LoadAsync(directory, cancellationToken);
        return loaded.Value is { } other
            ? new ProjectComparison(other.Draft.Name, other.Version, Comparison.Compare(other.Draft.Modules, draft.Modules))
            : loaded.Failure<ProjectComparison>();
    }
}

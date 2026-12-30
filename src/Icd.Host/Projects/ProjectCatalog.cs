using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Rules;
using Icd.Host.Git;

namespace Icd.Host.Projects;

/// <summary>A project in the list of projects. It is not compiled, so only <c>icd.json</c> was checked.</summary>
public sealed record ProjectSummary(string Directory, string Folder, string? Name, string? Version, int Modules, GitStatus Git, IReadOnlyList<Issue> Errors);

/// <param name="Name">The name of the other project.</param>
/// <param name="Changes">The changes from the other project to the draft.</param>
public sealed record ProjectComparison(string Name, string Version, IReadOnlyList<Change> Changes);

/// <summary>The projects on this computer, whether they are open or not.</summary>
public sealed class ProjectCatalog(ProjectStore store, IGitStatusReader git, SettingsFile settings)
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

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(CancellationToken cancellationToken)
    {
        if (settings.Root is not { } root)
        {
            return [];
        }

        return await Task.WhenAll(Folders.FindProjects(root).Select(async directory =>
        {
            var loaded = ProjectLoader.Load(directory);
            return new ProjectSummary(
                directory, Path.GetRelativePath(root, directory), loaded.Project?.Name, loaded.Project?.Version,
                loaded.Project?.Modules.Count ?? 0, await git.ReadAsync(directory, cancellationToken), loaded.Errors);
        }));
    }

    /// <summary>Creates a project inside a Git repository.</summary>
    public async Task<Outcome<ProjectSnapshot>> CreateAsync(string parent, string folder, string name, CancellationToken cancellationToken)
    {
        if (Folders.Missing(parent, "path") is { } missing)
        {
            return Outcome<ProjectSnapshot>.Fail(missing);
        }

        var status = await git.ReadAsync(parent, cancellationToken);
        return status.Result == GitCheckResult.Ok
            ? await store.CreateAsync(parent, folder, name, cancellationToken)
            : Outcome<ProjectSnapshot>.Fail(status.Problem) with { Git = status };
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

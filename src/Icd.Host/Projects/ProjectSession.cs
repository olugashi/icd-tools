using Icd.Core;
using Icd.Core.Export;
using Icd.Core.Model;
using Icd.Core.Rules;
using Icd.Host.Git;

namespace Icd.Host.Projects;

/// <summary>A project after an operation on it, with the Git state that the operation left.</summary>
public sealed record OpenedProject(ProjectSnapshot Project, GitStatus Git);

/// <param name="Folder">The folder of the last export, or null.</param>
public sealed record ExportOptions(ExportSource Source, string? Folder);

/// <summary>The project that the user works on. Operations that use its files run one at a time.</summary>
public sealed class ProjectSession(ProjectStore store, DocumentStore documents, IGitStatusReader git, SettingsFile settings)
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>The folder of the open project, or null.</summary>
    public string? OpenDirectory { get; private set; }

    /// <param name="confirmed">The user saw the Git state and wants to continue.</param>
    public Task<Outcome<OpenedProject>> OpenAsync(string directory, bool confirmed, CancellationToken cancellationToken) =>
        ExclusiveAsync(async () =>
        {
            if (Folders.Missing(directory, "directory") is { } missing)
            {
                return Outcome<OpenedProject>.Fail(missing);
            }

            directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            var status = await git.ReadAsync(directory, cancellationToken);
            if (status.Decision == OpenDecision.Refuse || (status.Decision == OpenDecision.Confirm && !confirmed))
            {
                return Outcome<OpenedProject>.Conflict(status.Problem) with { Git = status };
            }

            var loaded = await store.LoadAsync(directory, cancellationToken);
            if (loaded.Value is not { } project)
            {
                return loaded.Failure<OpenedProject>();
            }

            OpenDirectory = directory;
            return new OpenedProject(project, status);
        }, cancellationToken);

    public void Close() => OpenDirectory = null;

    public Task<Outcome<OpenedProject>> ReloadAsync(CancellationToken cancellationToken) =>
        ChangeAsync(directory => store.LoadAsync(directory, cancellationToken), cancellationToken);

    public Task<Outcome<OpenedProject>> SaveAsync(IcdDraft draft, string revision, CancellationToken cancellationToken) =>
        ChangeAsync(directory => store.SaveAsync(directory, draft, revision, cancellationToken), cancellationToken);

    public Task<Outcome<OpenedProject>> IncludeAsync(string path, string name, string revision, CancellationToken cancellationToken) =>
        ChangeAsync(directory => store.IncludeAsync(directory, path, name, revision, cancellationToken), cancellationToken);

    public Task<Outcome<OpenedProject>> PublishAsync(string version, string revision, CancellationToken cancellationToken) =>
        ChangeAsync(directory => store.PublishAsync(directory, version, revision, cancellationToken), cancellationToken);

    /// <summary>
    /// Writes the documents of the published version. This is not a part of publishing, because a version
    /// stays published even if its documents cannot be written.
    /// </summary>
    public Task<Outcome<DocumentResult>> CreateDocumentsAsync(CancellationToken cancellationToken) =>
        WithProjectAsync(async directory =>
        {
            var loaded = await store.LoadAsync(directory, cancellationToken);
            return loaded.Value is { } project
                ? await documents.CreateAsync(project, cancellationToken)
                : loaded.Failure<DocumentResult>();
        }, cancellationToken);

    /// <summary>Checks a draft. It does not wait for other operations, because it runs after each edit.</summary>
    public async Task<Outcome<DraftCheck>> CheckAsync(IcdDraft draft, CancellationToken cancellationToken) =>
        OpenDirectory is { } directory ? await store.CheckAsync(directory, draft, cancellationToken) : NoneOpen<DraftCheck>();

    public Task<Outcome<ExportOptions>> ExportOptionsAsync(CancellationToken cancellationToken) =>
        WithProjectAsync(async directory =>
        {
            var loaded = await store.LoadAsync(directory, cancellationToken);
            if (loaded.Value is not { } project)
            {
                return loaded.Failure<ExportOptions>();
            }

            var source = ExportStore.Source(project);
            return source.Value is null
                ? source.Failure<ExportOptions>()
                : new ExportOptions(source.Value, settings.ExportFolder(directory));
        }, cancellationToken);

    public Task<Outcome<ExportResult>> ExportAsync(string folder, IReadOnlyList<string> languages, CancellationToken cancellationToken) =>
        WithProjectAsync(async directory =>
        {
            if (Folders.Missing(folder, "folder") is { } missing)
            {
                return Outcome<ExportResult>.Fail(missing);
            }

            // Git keeps the history of the exported code, and brings back a file that was replaced by mistake.
            var status = await git.ReadAsync(folder, cancellationToken);
            if (status.Result != GitCheckResult.Ok)
            {
                return Outcome<ExportResult>.Fail(
                    status.Result == GitCheckResult.NotARepository ? new Issue("export.not_a_repository", "") : status.Problem);
            }

            var loaded = await store.LoadAsync(directory, cancellationToken);
            if (loaded.Value is not { } project)
            {
                return loaded.Failure<ExportResult>();
            }

            var result = ExportStore.Export(project, folder, languages);
            if (result.Value is not null)
            {
                settings.RememberExport(directory, result.Value.Folder);
            }

            return result;
        }, cancellationToken);

    /// <summary>Runs an operation that gives the new state of the project, and adds the Git state after it.</summary>
    private Task<Outcome<OpenedProject>> ChangeAsync(
        Func<string, Task<Outcome<ProjectSnapshot>>> action, CancellationToken cancellationToken) =>
        WithProjectAsync(async directory =>
        {
            var result = await action(directory);

            // The files are already written, so the answer must be complete even if the browser disconnects.
            return result.Value is { } project
                ? new OpenedProject(project, await git.ReadAsync(directory, CancellationToken.None))
                : result.Failure<OpenedProject>();
        }, cancellationToken);

    private Task<Outcome<T>> WithProjectAsync<T>(Func<string, Task<Outcome<T>>> action, CancellationToken cancellationToken) where T : class =>
        ExclusiveAsync(async () => OpenDirectory is { } directory ? await action(directory) : NoneOpen<T>(), cancellationToken);

    private async Task<Outcome<T>> ExclusiveAsync<T>(Func<Task<Outcome<T>>> action, CancellationToken cancellationToken) where T : class
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _lock.Release();
        }
    }

    private static Outcome<T> NoneOpen<T>() where T : class => Outcome<T>.Conflict(new Issue("project.none_open", ""));
}

using Icd.Core;
using Icd.Core.Export;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Rules;

namespace Icd.Host.Projects;

/// <param name="Folder">The folder of the last export, or null.</param>
public sealed record ExportOptions(ExportSource Source, string? Folder);

/// <summary>The project that the user works on. Operations that use its files run one at a time.</summary>
public sealed class ProjectSession(ProjectStore store, DocumentStore documents, SettingsFile settings)
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>The folder of the open project, or null.</summary>
    public string? OpenDirectory { get; private set; }

    public Task<Outcome<ProjectSnapshot>> OpenAsync(string directory, CancellationToken cancellationToken) =>
        ExclusiveAsync(async () =>
        {
            if (Folders.Missing(directory, "directory") is { } missing)
            {
                return Outcome<ProjectSnapshot>.Fail(missing);
            }

            directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
            var loaded = await store.LoadAsync(directory, cancellationToken);
            if (loaded.Value is not { } project)
            {
                return loaded.Failure<ProjectSnapshot>();
            }

            OpenDirectory = directory;
            // The start screen lists this project the next time, unless the user already chose a folder.
            settings.Root ??= directory;
            settings.SetRemoved(directory, false);
            return project;
        }, cancellationToken);

    public void Close() => OpenDirectory = null;

    public Task<Outcome<ProjectSnapshot>> ReloadAsync(CancellationToken cancellationToken) =>
        WithProjectAsync(directory => store.LoadAsync(directory, cancellationToken), cancellationToken);

    public Task<Outcome<ProjectSnapshot>> SaveAsync(IcdDraft draft, string revision, CancellationToken cancellationToken) =>
        WithProjectAsync(directory => store.SaveAsync(directory, draft, revision, cancellationToken), cancellationToken);

    public Task<Outcome<ProjectSnapshot>> IncludeAsync(string path, string name, string revision, CancellationToken cancellationToken) =>
        WithProjectAsync(directory => store.IncludeAsync(directory, path, name, revision, cancellationToken), cancellationToken);

    public Task<Outcome<ProjectSnapshot>> ImportAsync(IReadOnlyList<ImportFile> files, string revision, CancellationToken cancellationToken) =>
        WithProjectAsync(directory => store.ImportAsync(directory, files, revision, cancellationToken), cancellationToken);

    public Task<Outcome<ProjectSnapshot>> PublishAsync(string version, string revision, CancellationToken cancellationToken) =>
        WithProjectAsync(directory => store.PublishAsync(directory, version, revision, cancellationToken), cancellationToken);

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

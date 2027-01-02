using System.Text;
using System.Text.RegularExpressions;
using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Proto;
using Icd.Core.Rules;
using Icd.Host.Tools;

namespace Icd.Host.Projects;

/// <summary>Loads and saves projects. No file changes unless every check passes.</summary>
public sealed partial class ProjectStore(IProtoCompiler compiler)
{
    private const string FirstVersion = "1.0.0";
    private static readonly Issue ChangedOnDisk = new("project.changed_on_disk", "");

    public async Task<Outcome<ProjectSnapshot>> LoadAsync(string directory, CancellationToken cancellationToken)
    {
        var loaded = await ReadAsync(directory, cancellationToken);
        return loaded.Value is { } project ? project.Snapshot : loaded.Failure<ProjectSnapshot>();
    }

    /// <summary>Saves a draft. Only modules with a different content are written.</summary>
    public async Task<Outcome<ProjectSnapshot>> SaveAsync(
        string directory, IcdDraft draft, string revision, CancellationToken cancellationToken)
    {
        var loaded = await ReadRevisionAsync(directory, revision, cancellationToken);
        if (loaded.Value is not { Snapshot: var current })
        {
            return loaded.Failure<ProjectSnapshot>();
        }

        draft = Normalizer.Normalize(Normalizer.CleanComments(draft), current.Published);
        var validation = Validator.Validate(draft);
        if (validation.Errors.Count > 0)
        {
            return Outcome<ProjectSnapshot>.Fail(validation.Errors);
        }

        var known = current.Draft.Modules.ToDictionary(m => m.Path);
        if (draft.Modules.FirstOrDefault(m => !known.ContainsKey(m.Path) && File.Exists(Path.Combine(directory, m.Path))) is { } unlisted)
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("module.file_exists", unlisted.Path));
        }

        var changed = draft.Modules.Where(m => !known.TryGetValue(m.Path, out var old) || !SameFile(old, m)
            || current.Warnings.Any(w => w.Code == DescriptorReader.SystemDetailsRemoved && w.Location == m.Path)).ToList();
        var types = new TypeIndex(draft.Modules);
        var written = changed.ToDictionary(m => m.Path, m => Encoding.UTF8.GetBytes(ProtoWriter.Write(m, types)));
        var kept = ProjectFolder.ReadModules(directory, draft.Modules.Select(m => m.Path).Where(p => !written.ContainsKey(p)));
        if (await VerifyAsync(draft, written.Concat(kept).ToDictionary(), cancellationToken) is { Count: > 0 } problems)
        {
            return Outcome<ProjectSnapshot>.Fail(problems);
        }

        var transaction = new FileTransaction(directory);
        foreach (var (path, content) in written)
        {
            transaction.Write(path, content);
        }

        foreach (var path in known.Keys.Except(draft.Modules.Select(m => m.Path)))
        {
            transaction.Delete(path);
        }

        var entries = Entries(draft).ToList();
        if (draft.Name != current.Draft.Name || !entries.SequenceEqual(Entries(current.Draft)))
        {
            transaction.Write(ProjectFile.FileName, ProjectJson(draft.Name, current.Version, entries));
        }

        WriteOptions(directory, transaction);

        // The checks above take time, in which another program can change the files.
        return ProjectFolder.Revision(directory, known.Keys) != revision
            ? Outcome<ProjectSnapshot>.Conflict(ChangedOnDisk)
            : await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Adds an existing <c>.proto</c> file to the project.</summary>
    public async Task<Outcome<ProjectSnapshot>> IncludeAsync(
        string directory, string path, string name, string revision, CancellationToken cancellationToken)
    {
        var loaded = await ReadRevisionAsync(directory, revision, cancellationToken);
        if (loaded.Value is not { Snapshot: var current })
        {
            return loaded.Failure<ProjectSnapshot>();
        }

        if (!ProjectFile.IsModulePath(path) || !ProjectFile.IsModuleName(name)
            || current.Draft.Modules.Any(m => m.Name == name || m.Path == path) || !File.Exists(Path.Combine(directory, path)))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("module.cannot_include", path));
        }

        // Compile the larger project first. A file that does not fit would make the project unreadable.
        List<ModuleEntry> entries = [.. Entries(current.Draft), new ModuleEntry(name, path, null)];
        var candidate = await CompileAsync(directory, new IcdProject(current.Draft.Name, current.Version, entries), [], cancellationToken);
        if (candidate.Value is null)
        {
            return candidate.Failure<ProjectSnapshot>();
        }

        var transaction = new FileTransaction(directory);
        transaction.Write(ProjectFile.FileName, ProjectJson(current.Draft.Name, current.Version, entries));
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Copies <c>.proto</c> files from outside the project into it, as new modules.</summary>
    public async Task<Outcome<ProjectSnapshot>> ImportAsync(
        string directory, IReadOnlyList<ImportFile> files, string revision, CancellationToken cancellationToken)
    {
        var loaded = await ReadRevisionAsync(directory, revision, cancellationToken);
        if (loaded.Value is not { Snapshot: var current })
        {
            return loaded.Failure<ProjectSnapshot>();
        }

        var plan = ProtoImport.Plan(files, [.. Entries(current.Draft)]);
        if (plan.Errors.Count > 0)
        {
            return Outcome<ProjectSnapshot>.Fail(plan.Errors);
        }

        if (plan.Files.Keys.FirstOrDefault(p => File.Exists(Path.Combine(directory, p))) is { } taken)
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("module.file_exists", taken));
        }

        // Compile the larger project first. A file that does not fit would make the project unreadable.
        List<ModuleEntry> entries = [.. Entries(current.Draft), .. plan.Modules];
        var candidate = await CompileAsync(
            directory, new IcdProject(current.Draft.Name, current.Version, entries), [], cancellationToken, plan.Files);
        if (candidate.Value is null)
        {
            return candidate.Failure<ProjectSnapshot>();
        }

        var transaction = new FileTransaction(directory);
        foreach (var (path, content) in plan.Files)
        {
            transaction.Write(path, content);
        }

        transaction.Write(ProjectFile.FileName, ProjectJson(current.Draft.Name, current.Version, entries));
        WriteOptions(directory, transaction);
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Publishes the saved project as a new version.</summary>
    public async Task<Outcome<ProjectSnapshot>> PublishAsync(
        string directory, string version, string revision, CancellationToken cancellationToken)
    {
        var loaded = await ReadRevisionAsync(directory, revision, cancellationToken);
        if (loaded.Value is not { Snapshot: var current, Image: var image })
        {
            return loaded.Failure<ProjectSnapshot>();
        }

        var validation = Validator.Validate(current.Draft);
        if (validation.Errors.Count > 0)
        {
            return Outcome<ProjectSnapshot>.Fail(validation.Errors);
        }

        // An empty published version cannot be told apart from a damaged one, so the project would not open again.
        if (current.Draft.Modules.Count == 0)
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("publish.no_modules", ""));
        }

        if (IcdVersion.TryParse(version) is not { } next)
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("version.invalid", "version", version));
        }

        if (current.Published is not null)
        {
            var changes = await CompareWithPublishedAsync(current, cancellationToken);
            if (changes.Count == 0)
            {
                return Outcome<ProjectSnapshot>.Fail(new Issue("publish.no_changes", ""));
            }

            if (IcdVersion.TryParse(current.Version)?.CheckNext(next, changes) is { } problem)
            {
                return Outcome<ProjectSnapshot>.Fail(problem);
            }
        }

        var transaction = new FileTransaction(directory);
        transaction.Write(ProjectFolder.BaselineFile, image);
        transaction.Write(ProjectFile.FileName, ProjectJson(current.Draft.Name, next.ToString(), Entries(current.Draft)));
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>
    /// Compares the saved project with its published version. The rules of <c>buf</c> are a second check:
    /// a breaking change that only <c>buf</c> finds is added to the list.
    /// </summary>
    public async Task<IReadOnlyList<Change>> CompareWithPublishedAsync(ProjectSnapshot project, CancellationToken cancellationToken)
    {
        if (project.Published is null)
        {
            return [];
        }

        var changes = Comparison.Compare(project.Published, project.Draft.Modules);
        if (changes.Any(c => c.Impact == Impact.Breaking))
        {
            return changes;
        }

        var baseline = await File.ReadAllBytesAsync(Path.Combine(project.Directory, ProjectFolder.BaselineFile), cancellationToken);
        var files = ProjectFolder.ReadModules(project.Directory, project.Draft.Modules.Select(m => m.Path));
        var breaking = await compiler.FindBreakingAsync(files, baseline, cancellationToken);
        return [.. changes, .. breaking.Select(b => new Change("other", Impact.Breaking, "", b.Location, null, b.Parameters.FirstOrDefault()))];
    }

    /// <summary>
    /// Checks a draft of a project without saving it. It reads only the version and the published modules from disk,
    /// so that it is fast enough to run after each edit.
    /// </summary>
    public async Task<DraftCheck> CheckAsync(string directory, IcdDraft draft, CancellationToken cancellationToken)
    {
        var baseline = await ProjectFolder.ReadBaselineAsync(directory, cancellationToken);
        return DraftCheck.Run(
            draft,
            baseline is null ? null : DescriptorReader.Read(baseline).Modules,
            ProjectLoader.Load(directory).Project?.Version ?? FirstVersion);
    }

    /// <summary>Creates an empty project. The folder must not contain a project, and is created if it is missing.</summary>
    public async Task<Outcome<ProjectSnapshot>> CreateAsync(string directory, string name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("name.required", "name"));
        }

        // Other files, such as a README, can stay.
        if (new[] { ProjectFile.FileName, ProjectFolder.BaselineFile, "proto" }.Any(p => Path.Exists(Path.Combine(directory, p))))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("project.folder_in_use", "directory", directory));
        }

        var transaction = new FileTransaction(directory);
        transaction.Write(ProjectFile.FileName, ProjectJson(name, FirstVersion, []));
        WriteOptions(directory, transaction);
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Reads the project, and fails if its files are not the ones that the user edited.</summary>
    private async Task<Outcome<CompiledProject>> ReadRevisionAsync(string directory, string revision, CancellationToken cancellationToken)
    {
        var loaded = await ReadAsync(directory, cancellationToken);
        return loaded.Value is { } project && project.Snapshot.Revision != revision ? Outcome<CompiledProject>.Conflict(ChangedOnDisk) : loaded;
    }

    private async Task<Outcome<CompiledProject>> ReadAsync(string directory, CancellationToken cancellationToken)
    {
        directory = Path.GetFullPath(directory);
        var loaded = ProjectLoader.Load(directory);
        return loaded.Project is null
            ? Outcome<CompiledProject>.Fail(loaded.Errors)
            : await CompileAsync(directory, loaded.Project, loaded.Warnings, cancellationToken);
    }

    /// <param name="added">Files of the project that are not on disk yet.</param>
    private async Task<Outcome<CompiledProject>> CompileAsync(
        string directory, IcdProject project, IReadOnlyList<Issue> warnings, CancellationToken cancellationToken,
        IReadOnlyDictionary<string, byte[]>? added = null)
    {
        var paths = project.Modules.Select(m => m.Path).ToList();
        var revision = ProjectFolder.Revision(directory, paths);
        var files = ProjectFolder.ReadModules(directory, paths.Where(p => added?.ContainsKey(p) != true));
        foreach (var (path, content) in added ?? new Dictionary<string, byte[]>())
        {
            files[path] = content;
        }

        var compiled = await compiler.CompileAsync(files, cancellationToken);
        if (compiled.Image is null)
        {
            return Outcome<CompiledProject>.Fail(compiled.Errors);
        }

        var read = DescriptorReader.Read(compiled.Image);
        if (read.Errors.Count > 0)
        {
            return Outcome<CompiledProject>.Fail(read.Errors);
        }

        IReadOnlyList<IcdModule>? published = null;
        if (await ProjectFolder.ReadBaselineAsync(directory, cancellationToken) is { } baseline)
        {
            var result = DescriptorReader.Read(baseline);
            if (result.Errors.Count > 0 || result.Modules.Count == 0)
            {
                return Outcome<CompiledProject>.Fail(new Issue("project.baseline_invalid", ProjectFolder.BaselineFile));
            }

            published = result.Modules;
        }

        var modules = project.Modules
            .Select(entry => read.Modules.First(m => m.Path == entry.Path) with { Name = entry.Name, Owner = entry.Owner })
            .ToList();
        return new CompiledProject(
            new ProjectSnapshot(
                directory, project.Version, new IcdDraft(project.Name, modules), published, revision, [.. warnings, .. read.Warnings]),
            compiled.Image);
    }

    /// <summary>Reads the new files back. This proves that nothing was lost before a file is replaced.</summary>
    private async Task<IReadOnlyList<Issue>> VerifyAsync(
        IcdDraft draft, IReadOnlyDictionary<string, byte[]> files, CancellationToken cancellationToken)
    {
        var compiled = await compiler.CompileAsync(files, cancellationToken);
        if (compiled.Image is null)
        {
            return compiled.Errors;
        }

        var result = DescriptorReader.Read(compiled.Image).Modules;
        var lost = draft.Modules.FirstOrDefault(m => result.FirstOrDefault(r => r.Path == m.Path) is not { } same || !SameFile(same, m));
        return lost is null ? [] : [new Issue("save.verification_failed", lost.Path)];
    }

    private async Task<Outcome<ProjectSnapshot>> CommitAsync(string directory, FileTransaction transaction, CancellationToken cancellationToken)
    {
        // After this point the work must finish, even if the browser disconnects.
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return await LoadAsync(directory, CancellationToken.None);
    }

    private static void WriteOptions(string directory, FileTransaction transaction)
    {
        if (!ProjectFolder.HasCurrentOptions(directory))
        {
            transaction.Write(OptionsProto.ProjectPath, Encoding.UTF8.GetBytes(OptionsProto.Content));
        }
    }

    /// <summary>Compares the part of two modules that is stored in their <c>.proto</c> file.</summary>
    private static bool SameFile(IcdModule left, IcdModule right)
    {
        return ModelComparer.SameContent(Content(left), Content(right));

        static IcdModule Content(IcdModule module) => module with { Name = "", Owner = null };
    }

    private static IEnumerable<ModuleEntry> Entries(IcdDraft draft) =>
        draft.Modules.Select(m => new ModuleEntry(m.Name, m.Path, string.IsNullOrEmpty(m.Owner) ? null : m.Owner));

    private static byte[] ProjectJson(string name, string version, IEnumerable<ModuleEntry> modules) =>
        Encoding.UTF8.GetBytes(ProjectFile.Write(name, version, modules));

    /// <param name="Image">The descriptor set of the modules. Publishing keeps it as the baseline.</param>
    private sealed record CompiledProject(ProjectSnapshot Snapshot, byte[] Image);
}

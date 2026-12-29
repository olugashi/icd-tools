using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Proto;
using Icd.Core.Rules;
using Icd.Host.Tools;

namespace Icd.Host.Projects;

/// <summary>A project as it is on disk.</summary>
/// <param name="Published">The modules of the last published version, or null.</param>
/// <param name="Revision">Identifies the content of all project files.</param>
public sealed record ProjectSnapshot(
    string Directory, string Version, IcdDraft Draft, IReadOnlyList<IcdModule>? Published, string Revision, IReadOnlyList<Issue> Warnings);

public enum FailureKind
{
    /// <summary>The content is not valid.</summary>
    Invalid,

    /// <summary>The files changed on disk.</summary>
    Conflict,
}

/// <summary>A value, or the reasons why there is none.</summary>
public sealed record Outcome<T>(T? Value, IReadOnlyList<Issue> Errors, FailureKind Kind = FailureKind.Invalid) where T : class
{
    public static implicit operator Outcome<T>(T value) => new(value, []);

    public static Outcome<T> Fail(params IReadOnlyList<Issue> errors) => new(null, errors);

    public static Outcome<T> Conflict() => new(null, [new Issue("project.changed_on_disk", "")], FailureKind.Conflict);
}

/// <summary>Loads and saves projects. No file changes unless every check passes.</summary>
public sealed partial class ProjectStore(BufTool buf)
{
    public const string BaselineFile = "baseline.binpb";

    public async Task<Outcome<ProjectSnapshot>> LoadAsync(string directory, CancellationToken cancellationToken)
    {
        var loaded = ProjectLoader.Load(directory);
        return loaded.Project is null
            ? Outcome<ProjectSnapshot>.Fail(loaded.Errors)
            : (await LoadAsync(loaded.Project, loaded.Warnings, cancellationToken)).Snapshot;
    }

    /// <summary>Saves a draft. Only modules with a different content are written.</summary>
    public async Task<Outcome<ProjectSnapshot>> SaveAsync(
        string directory, IcdDraft draft, string revision, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(directory, cancellationToken);
        if (loaded.Value is not { } current)
        {
            return loaded;
        }

        if (current.Revision != revision)
        {
            return Outcome<ProjectSnapshot>.Conflict();
        }

        draft = Normalizer.Normalize(Normalizer.CleanComments(draft), current.Published);
        var validation = Validator.Validate(draft);
        if (validation.Errors.Count > 0)
        {
            return Outcome<ProjectSnapshot>.Fail(validation.Errors);
        }

        var types = new TypeIndex(draft.Modules);
        var transaction = new FileTransaction(directory);
        var files = new Dictionary<string, byte[]>();
        foreach (var module in draft.Modules)
        {
            var original = current.Draft.Modules.FirstOrDefault(m => m.Path == module.Path);
            var file = Path.Combine(directory, module.Path);
            if (original is null && File.Exists(file))
            {
                return Outcome<ProjectSnapshot>.Fail(new Issue("module.file_exists", module.Path));
            }

            if (original is not null && ModelComparer.SameContent(Content(original), Content(module)))
            {
                files[module.Path] = await File.ReadAllBytesAsync(file, cancellationToken);
                continue;
            }

            files[module.Path] = Encoding.UTF8.GetBytes(ProtoWriter.Write(module, types));
            transaction.Write(module.Path, files[module.Path]);
        }

        var compiled = await buf.CompileAsync(files, cancellationToken);
        if (compiled.Image is null)
        {
            return Outcome<ProjectSnapshot>.Fail(compiled.Errors);
        }

        // Read the result back. This proves that nothing was lost before a file is replaced.
        var written = DescriptorReader.Read(compiled.Image);
        foreach (var module in draft.Modules)
        {
            var result = written.Modules.FirstOrDefault(m => m.Path == module.Path);
            if (result is null || !ModelComparer.SameContent(Content(result), Content(module)))
            {
                return Outcome<ProjectSnapshot>.Fail(new Issue("save.verification_failed", module.Path));
            }
        }

        foreach (var removed in current.Draft.Modules.Where(m => draft.Modules.All(d => d.Path != m.Path)))
        {
            transaction.Delete(removed.Path);
        }

        var entries = Entries(draft).ToList();
        if (draft.Name != current.Draft.Name || !entries.SequenceEqual(Entries(current.Draft)))
        {
            transaction.Write(ProjectLoader.FileName, ProjectJson(draft.Name, current.Version, entries));
        }

        WriteOptions(directory, transaction);
        return Revision(directory, current.Draft.Modules.Select(m => m.Path)) != revision
            ? Outcome<ProjectSnapshot>.Conflict()
            : await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Adds an existing <c>.proto</c> file to the project.</summary>
    public async Task<Outcome<ProjectSnapshot>> IncludeAsync(
        string directory, string path, string name, string revision, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(directory, cancellationToken);
        if (loaded.Value is not { } current)
        {
            return loaded;
        }

        if (current.Revision != revision)
        {
            return Outcome<ProjectSnapshot>.Conflict();
        }

        if (!ProjectLoader.IsModulePath(path) || !ProjectLoader.IsModuleName(name)
            || current.Draft.Modules.Any(m => m.Name == name || m.Path == path) || !File.Exists(Path.Combine(directory, path)))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("module.cannot_include", path));
        }

        List<ModuleEntry> entries = [.. Entries(current.Draft), new ModuleEntry(name, path, null)];
        var (candidate, _) = await LoadAsync(new IcdProject(directory, current.Draft.Name, current.Version, entries), [], cancellationToken);
        if (candidate.Value is null)
        {
            return candidate;
        }

        var transaction = new FileTransaction(directory);
        transaction.Write(ProjectLoader.FileName, ProjectJson(current.Draft.Name, current.Version, entries));
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    /// <summary>Publishes the saved project as a new version.</summary>
    public async Task<Outcome<ProjectSnapshot>> PublishAsync(
        string directory, string version, string revision, CancellationToken cancellationToken)
    {
        var project = ProjectLoader.Load(directory);
        if (project.Project is null)
        {
            return Outcome<ProjectSnapshot>.Fail(project.Errors);
        }

        var (loaded, image) = await LoadAsync(project.Project, project.Warnings, cancellationToken);
        if (loaded.Value is not { } current)
        {
            return loaded;
        }

        if (current.Revision != revision)
        {
            return Outcome<ProjectSnapshot>.Conflict();
        }

        var validation = Validator.Validate(current.Draft);
        if (validation.Errors.Count > 0)
        {
            return Outcome<ProjectSnapshot>.Fail(validation.Errors);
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
        transaction.Write(BaselineFile, image!);
        transaction.Write(ProjectLoader.FileName, ProjectJson(current.Draft.Name, next.ToString(), Entries(current.Draft)));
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

        var baseline = await File.ReadAllBytesAsync(Path.Combine(project.Directory, BaselineFile), cancellationToken);
        var breaking = await buf.FindBreakingAsync(ReadFiles(project.Directory, project.Draft.Modules.Select(m => m.Path)), baseline, cancellationToken);
        return [.. changes, .. breaking.Select(b => new Change("other", Impact.Breaking, "", b.Location, null, b.Parameters.FirstOrDefault()))];
    }

    /// <summary>Creates an empty project in a new folder.</summary>
    public async Task<Outcome<ProjectSnapshot>> CreateAsync(string parent, string folder, string name, CancellationToken cancellationToken)
    {
        if (!FolderName().IsMatch(folder))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("project.folder_invalid", "folder", folder));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("name.required", "name"));
        }

        var directory = Path.Combine(parent, folder);
        if (Path.Exists(directory))
        {
            return Outcome<ProjectSnapshot>.Fail(new Issue("project.folder_exists", "folder", folder));
        }

        var transaction = new FileTransaction(directory);
        transaction.Write(ProjectLoader.FileName, ProjectJson(name, "1.0.0", []));
        WriteOptions(directory, transaction);
        return await CommitAsync(directory, transaction, cancellationToken);
    }

    private async Task<Outcome<ProjectSnapshot>> CommitAsync(string directory, FileTransaction transaction, CancellationToken cancellationToken)
    {
        // After this point the work must finish, even if the browser disconnects.
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return await LoadAsync(directory, CancellationToken.None);
    }

    private async Task<(Outcome<ProjectSnapshot> Snapshot, byte[]? Image)> LoadAsync(
        IcdProject project, IReadOnlyList<Issue> warnings, CancellationToken cancellationToken)
    {
        var paths = project.Modules.Select(m => m.Path).ToList();
        var revision = Revision(project.Directory, paths);
        var compiled = await buf.CompileAsync(ReadFiles(project.Directory, paths), cancellationToken);
        if (compiled.Image is null)
        {
            return (Outcome<ProjectSnapshot>.Fail(compiled.Errors), null);
        }

        var read = DescriptorReader.Read(compiled.Image);
        if (read.Errors.Count > 0)
        {
            return (Outcome<ProjectSnapshot>.Fail(read.Errors), null);
        }

        IReadOnlyList<IcdModule>? published = null;
        var baseline = Path.Combine(project.Directory, BaselineFile);
        if (File.Exists(baseline))
        {
            var result = DescriptorReader.Read(await File.ReadAllBytesAsync(baseline, cancellationToken));
            if (result.Errors.Count > 0 || result.Modules.Count == 0)
            {
                return (Outcome<ProjectSnapshot>.Fail(new Issue("project.baseline_invalid", BaselineFile)), null);
            }

            published = result.Modules;
        }

        var modules = project.Modules
            .Select(entry => read.Modules.First(m => m.Path == entry.Path) with { Name = entry.Name, Owner = entry.Owner })
            .ToList();
        return (new ProjectSnapshot(
            project.Directory, project.Version, new IcdDraft(project.Name, modules), published, revision,
            [.. warnings, .. read.Warnings]), compiled.Image);
    }

    private static void WriteOptions(string directory, FileTransaction transaction)
    {
        var content = Encoding.UTF8.GetBytes(ProtoWriter.OptionsFile);
        var file = Path.Combine(directory, ProjectLoader.OptionsPath);

        // Git can check the file out with Windows line endings. That is not a difference.
        if (!File.Exists(file) || File.ReadAllText(file).ReplaceLineEndings("\n") != ProtoWriter.OptionsFile)
        {
            transaction.Write(ProjectLoader.OptionsPath, content);
        }
    }

    /// <summary>The part of a module that is stored in its <c>.proto</c> file.</summary>
    private static IcdModule Content(IcdModule module) => module with { Name = "", Owner = null };

    private static IEnumerable<ModuleEntry> Entries(IcdDraft draft) =>
        draft.Modules.Select(m => new ModuleEntry(m.Name, m.Path, string.IsNullOrEmpty(m.Owner) ? null : m.Owner));

    private static byte[] ProjectJson(string name, string version, IEnumerable<ModuleEntry> modules) =>
        Encoding.UTF8.GetBytes(ProjectFile.Write(name, version, modules));

    private static Dictionary<string, byte[]> ReadFiles(string directory, IEnumerable<string> paths) =>
        paths.ToDictionary(p => p, p => File.ReadAllBytes(Path.Combine(directory, p)));

    private static string Revision(string directory, IEnumerable<string> paths)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in paths.Order(StringComparer.Ordinal).Prepend(BaselineFile).Prepend(ProjectLoader.FileName))
        {
            var file = Path.Combine(directory, path);
            var content = File.Exists(file) ? SHA256.HashData(File.ReadAllBytes(file)) : [];
            hash.AppendData(Encoding.UTF8.GetBytes(path + "\0"));
            hash.AppendData(content);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*[A-Za-z0-9_-]\z")]
    private static partial Regex FolderName();
}

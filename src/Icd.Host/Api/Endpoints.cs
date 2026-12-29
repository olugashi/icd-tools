using Icd.Core;
using Icd.Core.Export;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Proto;
using Icd.Core.Rules;
using Icd.Host.Git;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Host.Api;

public static class Endpoints
{
    public static void MapIcdApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/state", StateAsync);
        api.MapGet("/folders", Folders);
        api.MapPut("/root", SetRoot);
        api.MapGet("/projects", ProjectsAsync);
        api.MapPost("/projects", CreateAsync);
        api.MapPost("/project/open", OpenAsync);
        api.MapPost("/project/close", Close);
        api.MapGet("/project", ReloadAsync);
        api.MapPut("/project", SaveAsync);
        api.MapPost("/project/check", CheckAsync);
        api.MapPost("/project/include", IncludeAsync);
        api.MapPost("/project/compare", CompareAsync);
        api.MapPost("/project/publish", PublishAsync);
        api.MapGet("/project/export", ExportOptionsAsync);
        api.MapPost("/project/export", ExportAsync);
        api.MapFallback("{**path}", () => Results.NotFound());
    }

    private static async Task<IResult> StateAsync(Workspace workspace, BufTool buf, GitStatusReader git, CancellationToken cancellationToken)
    {
        var status = await git.ReadAsync(AppContext.BaseDirectory, cancellationToken);
        return Results.Ok(new StateResponse(
            workspace.Root, workspace.OpenProject, await buf.VersionAsync(cancellationToken), status.Result != GitCheckResult.GitMissing));
    }

    private static IResult Folders(string? path)
    {
        path = string.IsNullOrWhiteSpace(path) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : path;
        if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path))
        {
            return Failure(new Issue("folder.not_found", "path", path));
        }

        path = Path.GetFullPath(path);
        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        var folders = Workspace.SubFolders(path).ToList();

        // At the top of a Windows drive, offer the other drives.
        if (parent is null && OperatingSystem.IsWindows())
        {
            folders.AddRange(DriveInfo.GetDrives().Where(d => d.IsReady && d.Name != path).Select(d => d.Name));
        }

        return Results.Ok(new FolderResponse(path, parent, folders));
    }

    private static IResult SetRoot(FolderRequest request, Workspace workspace)
    {
        if (!Path.IsPathFullyQualified(request.Path) || !Directory.Exists(request.Path))
        {
            return Failure(new Issue("folder.not_found", "path", request.Path));
        }

        workspace.Root = Path.GetFullPath(request.Path);
        return Results.NoContent();
    }

    private static async Task<IResult> ProjectsAsync(Workspace workspace, GitStatusReader git, CancellationToken cancellationToken)
    {
        if (workspace.Root is not { } root)
        {
            return Results.Ok(Array.Empty<ProjectSummary>());
        }

        var summaries = await Task.WhenAll(Workspace.FindProjects(root).Select(async directory =>
        {
            var loaded = ProjectLoader.Load(directory);
            return new ProjectSummary(
                directory, Path.GetRelativePath(root, directory), loaded.Project?.Name, loaded.Project?.Version,
                loaded.Project?.Modules.Count ?? 0, await git.ReadAsync(directory, cancellationToken), loaded.Errors);
        }));
        return Results.Ok(summaries);
    }

    private static async Task<IResult> CreateAsync(CreateRequest request, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken)
    {
        if (!Path.IsPathFullyQualified(request.Parent) || !Directory.Exists(request.Parent))
        {
            return Failure(new Issue("folder.not_found", "path", request.Parent));
        }

        var status = await git.ReadAsync(request.Parent, cancellationToken);
        if (status.Result != GitCheckResult.Ok)
        {
            return Results.Json(new ErrorResponse([GitIssue(status)], status), statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        var created = await store.CreateAsync(request.Parent, request.Folder, request.Name, cancellationToken);
        return created.Value is null ? Failure(created) : Results.Ok(new FolderRequest(created.Value.Directory));
    }

    private static Task<IResult> OpenAsync(
        OpenRequest request, Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        Exclusive(workspace, cancellationToken, async () =>
        {
            if (!Path.IsPathFullyQualified(request.Directory) || !Directory.Exists(request.Directory))
            {
                return Failure(new Issue("folder.not_found", "directory", request.Directory));
            }

            var directory = Path.GetFullPath(request.Directory);
            var status = await git.ReadAsync(directory, cancellationToken);
            if (status.Decision == OpenDecision.Refuse || (status.Decision == OpenDecision.Confirm && !request.Confirmed))
            {
                return Results.Json(new ErrorResponse([GitIssue(status)], status), statusCode: StatusCodes.Status409Conflict);
            }

            var loaded = await store.LoadAsync(directory, cancellationToken);
            if (loaded.Value is null)
            {
                return Failure(loaded);
            }

            workspace.OpenProject = directory;
            return Results.Ok(Describe(loaded.Value, status));
        });

    private static IResult Close(Workspace workspace)
    {
        workspace.OpenProject = null;
        return Results.NoContent();
    }

    private static Task<IResult> ReloadAsync(Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        WithProject(workspace, git, cancellationToken, directory => store.LoadAsync(directory, cancellationToken));

    private static Task<IResult> SaveAsync(
        SaveRequest request, Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        WithProject(workspace, git, cancellationToken, directory => store.SaveAsync(directory, request.Draft, request.Revision, cancellationToken));

    private static Task<IResult> IncludeAsync(
        IncludeRequest request, Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        WithProject(workspace, git, cancellationToken, directory =>
            store.IncludeAsync(directory, request.Path, request.Name, request.Revision, cancellationToken));

    private static Task<IResult> PublishAsync(
        PublishRequest request, Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        WithProject(workspace, git, cancellationToken, directory =>
            store.PublishAsync(directory, request.Version, request.Revision, cancellationToken));

    /// <summary>Checks a draft without saving it. It reads only the published version from disk.</summary>
    private static async Task<IResult> CheckAsync(DraftRequest request, Workspace workspace, CancellationToken cancellationToken)
    {
        if (workspace.OpenProject is not { } directory)
        {
            return NoProject();
        }

        IReadOnlyList<IcdModule>? published = null;
        var baseline = Path.Combine(directory, ProjectStore.BaselineFile);
        if (File.Exists(baseline))
        {
            published = DescriptorReader.Read(await File.ReadAllBytesAsync(baseline, cancellationToken)).Modules;
        }

        return Results.Ok(Check(request.Draft, published, ProjectLoader.Load(directory).Project?.Version ?? "1.0.0"));
    }

    private static async Task<IResult> CompareAsync(CompareRequest request, ProjectStore store, CancellationToken cancellationToken)
    {
        if (!Path.IsPathFullyQualified(request.Directory) || !Directory.Exists(request.Directory))
        {
            return Failure(new Issue("folder.not_found", "directory", request.Directory));
        }

        var other = await store.LoadAsync(Path.GetFullPath(request.Directory), cancellationToken);
        return other.Value is null
            ? Failure(other)
            : Results.Ok(new CompareResponse(
                other.Value.Draft.Name, other.Value.Version, Comparison.Compare(other.Value.Draft.Modules, request.Draft.Modules)));
    }

    private static Task<IResult> ExportOptionsAsync(Workspace workspace, ProjectStore store, CancellationToken cancellationToken) =>
        Exclusive(workspace, cancellationToken, async () =>
        {
            if (workspace.OpenProject is not { } directory)
            {
                return NoProject();
            }

            var project = await store.LoadAsync(directory, cancellationToken);
            if (project.Value is null)
            {
                return Failure(project);
            }

            var source = ExportStore.Source(project.Value);
            return source.Value is null
                ? Failure(source.Errors)
                : Results.Ok(new ExportOptionsResponse(
                    source.Value.Version, workspace.ExportFolder(directory),
                    [.. LanguageExport.All.Select(l => new ExportLanguage(l.Id, l.DisplayName, l.PackageName(source.Value.Names)))]));
        });

    private static Task<IResult> ExportAsync(
        ExportRequest request, Workspace workspace, ProjectStore store, GitStatusReader git, CancellationToken cancellationToken) =>
        Exclusive(workspace, cancellationToken, async () =>
        {
            if (workspace.OpenProject is not { } directory)
            {
                return NoProject();
            }

            if (!Path.IsPathFullyQualified(request.Folder) || !Directory.Exists(request.Folder))
            {
                return Failure(new Issue("folder.not_found", "folder", request.Folder));
            }

            // Git keeps the history of the exported code, and brings back a file that was replaced by mistake.
            var status = await git.ReadAsync(request.Folder, cancellationToken);
            if (status.Result != GitCheckResult.Ok)
            {
                return Failure(status.Result == GitCheckResult.NotARepository ? new Issue("export.not_a_repository", "") : GitIssue(status));
            }

            var project = await store.LoadAsync(directory, cancellationToken);
            if (project.Value is null)
            {
                return Failure(project);
            }

            var result = ExportStore.Export(project.Value, request.Folder, request.Languages);
            if (result.Value is null)
            {
                return Failure(result.Errors);
            }

            workspace.RememberExport(directory, result.Value.Folder);
            return Results.Ok(result.Value);
        });

    private static Task<IResult> WithProject(
        Workspace workspace, GitStatusReader git, CancellationToken cancellationToken, Func<string, Task<Outcome<ProjectSnapshot>>> action) =>
        Exclusive(workspace, cancellationToken, async () =>
        {
            if (workspace.OpenProject is not { } directory)
            {
                return NoProject();
            }

            var result = await action(directory);
            return result.Value is null ? Failure(result) : Results.Ok(Describe(result.Value, await git.ReadAsync(directory, CancellationToken.None)));
        });

    private static async Task<IResult> Exclusive(Workspace workspace, CancellationToken cancellationToken, Func<Task<IResult>> action)
    {
        await workspace.Lock.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            workspace.Lock.Release();
        }
    }

    private static ProjectResponse Describe(ProjectSnapshot project, GitStatus git) => new(
        project.Directory, project.Version, project.Revision, project.Published, project.Warnings, git,
        Check(project.Draft, project.Published, project.Version));

    private static CheckResponse Check(IcdDraft draft, IReadOnlyList<IcdModule>? published, string version)
    {
        var complete = Normalizer.Normalize(draft, published);
        var validation = Validator.Validate(complete);
        var types = new TypeIndex(complete.Modules);
        var changes = published is null ? [] : Comparison.Compare(published, complete.Modules);
        return new CheckResponse(
            complete, validation.Errors, validation.Warnings,
            complete.Modules.DistinctBy(m => m.Path).ToDictionary(m => m.Path, m => ProtoWriter.Write(m, types)),
            changes,
            published is null || changes.Count == 0 ? version : IcdVersion.TryParse(version)?.Next(changes).ToString() ?? version);
    }

    private static Issue GitIssue(GitStatus status) => status.Result switch
    {
        GitCheckResult.GitMissing => new Issue("git.missing", ""),
        GitCheckResult.NotARepository => new Issue("git.not_a_repository", ""),
        GitCheckResult.Failed => new Issue("git.failed", "", status.Error ?? ""),
        _ when status.Conflicts is { Count: > 0 } => new Issue("git.conflict", ""),
        _ => new Issue("git.confirm", ""),
    };

    private static IResult NoProject() =>
        Results.Json(new ErrorResponse([new Issue("project.none_open", "")]), statusCode: StatusCodes.Status409Conflict);

    private static IResult Failure(params IReadOnlyList<Issue> errors) =>
        Results.Json(new ErrorResponse(errors), statusCode: StatusCodes.Status422UnprocessableEntity);

    private static IResult Failure(Outcome<ProjectSnapshot> outcome) =>
        outcome.Kind == FailureKind.Conflict
            ? Results.Json(new ErrorResponse(outcome.Errors), statusCode: StatusCodes.Status409Conflict)
            : Failure(outcome.Errors);
}

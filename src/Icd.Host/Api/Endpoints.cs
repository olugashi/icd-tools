using Icd.Core.Export;
using Icd.Core.Rules;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Host.Api;

/// <summary>Translates between HTTP and the application. It makes no decisions about projects.</summary>
public static class Endpoints
{
    public static void MapIcdApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/state", StateAsync);
        api.MapGet("/folders", (string? path) => Result(Folders.Browse(path)));
        api.MapPost("/folders", (NewFolderRequest request) => Result(Folders.Create(request.Parent, request.Name)));
        api.MapPut("/root", (FolderRequest request, ProjectCatalog catalog) =>
            catalog.SelectRoot(request.Path) is { } problem ? Result(Outcome<object>.Fail(problem)) : Results.NoContent());

        api.MapGet("/projects", (ProjectCatalog catalog) => Results.Ok(catalog.List()));
        api.MapPost("/projects", async (CreateRequest request, ProjectCatalog catalog, CancellationToken cancellationToken) =>
            Result(await catalog.CreateAsync(request.Directory, request.Name, cancellationToken), p => new FolderRequest(p.Directory)));

        api.MapPut("/projects/removed", (RemovedRequest request, ProjectCatalog catalog) =>
            catalog.SetRemoved(request.Directory, request.Removed) is { } problem ? Result(Outcome<object>.Fail(problem)) : Results.NoContent());

        var project = api.MapGroup("/project");
        project.MapPost("/open", async (OpenRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.OpenAsync(request.Directory, cancellationToken), Describe));
        project.MapPost("/close", (ProjectSession session) =>
        {
            session.Close();
            return Results.NoContent();
        });
        project.MapGet("", async (ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.ReloadAsync(cancellationToken), Describe));
        project.MapPut("", async (SaveRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.SaveAsync(request.Draft, request.Revision, cancellationToken), Describe));
        project.MapPost("/check", async (DraftRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.CheckAsync(request.Draft, cancellationToken)));
        project.MapPost("/include", async (IncludeRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.IncludeAsync(request.Path, request.Name, request.Revision, cancellationToken), Describe));
        project.MapPost("/import", async (ImportRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.ImportAsync(request.Files, request.Revision, cancellationToken), Describe));
        project.MapPost("/compare", async (CompareRequest request, ProjectCatalog catalog, CancellationToken cancellationToken) =>
            Result(await catalog.CompareAsync(request.Draft, request.Directory, cancellationToken)));
        project.MapPost("/publish", async (PublishRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.PublishAsync(request.Version, request.Revision, cancellationToken), Describe));
        project.MapPost("/documents", async (ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.CreateDocumentsAsync(cancellationToken)));
        project.MapGet("/export", async (ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.ExportOptionsAsync(cancellationToken), Describe));
        project.MapPost("/export", async (ExportRequest request, ProjectSession session, CancellationToken cancellationToken) =>
            Result(await session.ExportAsync(request.Folder, request.Languages, cancellationToken)));

        api.MapFallback("{**path}", () => Results.NotFound());
    }

    private static async Task<IResult> StateAsync(
        SettingsFile settings, ProjectSession session, IProtoCompiler compiler, CancellationToken cancellationToken) =>
        Results.Ok(new StateResponse(settings.Root, session.OpenDirectory, await compiler.VersionAsync(cancellationToken)));

    private static ProjectResponse Describe(ProjectSnapshot project) => new(
        project.Directory, project.Version, project.Revision, project.Published, project.Warnings,
        DraftCheck.Run(project.Draft, project.Published, project.Version));

    private static ExportOptionsResponse Describe(ExportOptions options) => new(
        options.Source.Version, options.Folder,
        [.. LanguageExport.All.Select(l => new ExportLanguage(l.Id, l.DisplayName, l.PackageName(options.Source.Names)))]);

    private static IResult Result<T>(Outcome<T> outcome) where T : class => Result(outcome, value => value);

    private static IResult Result<T, TResponse>(Outcome<T> outcome, Func<T, TResponse> describe) where T : class =>
        outcome.Value is { } value
            ? Results.Ok(describe(value))
            : Results.Json(
                new ErrorResponse(outcome.Errors),
                statusCode: outcome.Kind == FailureKind.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status422UnprocessableEntity);
}

using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Projects;
using Icd.Core.Rules;

namespace Icd.Host.Api;

// These types, and the types of the application that they contain or that an endpoint returns, are the API contract.
// src/icd-ui/src/api/types.ts mirrors them.

public sealed record StateResponse(string? Root, string? OpenProject, string? BufVersion);

public sealed record FolderRequest(string Path);

public sealed record NewFolderRequest(string Parent, string Name);

public sealed record CreateRequest(string Directory, string Name);

public sealed record RemovedRequest(string Directory, bool Removed);

public sealed record OpenRequest(string Directory);

public sealed record DraftRequest(IcdDraft Draft);

public sealed record SaveRequest(IcdDraft Draft, string Revision);

public sealed record IncludeRequest(string Path, string Name, string Revision);

public sealed record ImportRequest(IReadOnlyList<ImportFile> Files, string Revision);

public sealed record CompareRequest(IcdDraft Draft, string Directory);

public sealed record PublishRequest(string Version, string Revision);

/// <param name="Published">The modules of the last published version, or null.</param>
public sealed record ProjectResponse(
    string Directory, string Version, string Revision, IReadOnlyList<IcdModule>? Published,
    IReadOnlyList<Issue> LoadWarnings, DraftCheck Check);

/// <param name="Version">The published version that an export uses.</param>
/// <param name="Folder">The folder of the last export, or null.</param>
public sealed record ExportOptionsResponse(string Version, string? Folder, IReadOnlyList<ExportLanguage> Languages);

public sealed record ExportLanguage(string Id, string Name, string Package);

public sealed record ExportRequest(string Folder, IReadOnlyList<string> Languages);

public sealed record ErrorResponse(IReadOnlyList<Issue> Errors);

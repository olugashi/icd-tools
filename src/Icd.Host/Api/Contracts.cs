using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Rules;
using Icd.Host.Git;

namespace Icd.Host.Api;

// These types are the API contract. src/icd-ui/src/api/types.ts mirrors them.

public sealed record StateResponse(string? Root, string? OpenProject, string? BufVersion, bool GitFound);

public sealed record FolderRequest(string Path);

public sealed record FolderResponse(string Path, string? Parent, IReadOnlyList<string> Folders);

public sealed record ProjectSummary(string Directory, string Folder, string? Name, string? Version, int Modules, GitStatus Git, IReadOnlyList<Issue> Errors);

public sealed record CreateRequest(string Parent, string Folder, string Name);

/// <param name="Confirmed">The user saw the Git state and wants to continue.</param>
public sealed record OpenRequest(string Directory, bool Confirmed = false);

public sealed record DraftRequest(IcdDraft Draft);

public sealed record SaveRequest(IcdDraft Draft, string Revision);

public sealed record IncludeRequest(string Path, string Name, string Revision);

public sealed record CompareRequest(IcdDraft Draft, string Directory);

public sealed record PublishRequest(string Version, string Revision);

/// <param name="Published">The modules of the last published version, or null.</param>
public sealed record ProjectResponse(
    string Directory, string Version, string Revision, IReadOnlyList<IcdModule>? Published,
    IReadOnlyList<Issue> LoadWarnings, GitStatus Git, CheckResponse Check);

/// <param name="Draft">The draft with assigned numbers and retired members.</param>
/// <param name="Previews">The resulting <c>.proto</c> text by module path.</param>
/// <param name="Changes">Changes since the last published version.</param>
public sealed record CheckResponse(
    IcdDraft Draft, IReadOnlyList<Issue> Errors, IReadOnlyList<Issue> Warnings, IReadOnlyDictionary<string, string> Previews,
    IReadOnlyList<Change> Changes, string SuggestedVersion);

public sealed record CompareResponse(string Name, string Version, IReadOnlyList<Change> Changes);

/// <param name="Version">The published version that an export uses.</param>
/// <param name="Folder">The folder of the last export, or null.</param>
public sealed record ExportOptionsResponse(string Version, string? Folder, IReadOnlyList<ExportLanguage> Languages);

public sealed record ExportLanguage(string Id, string Name, string Package);

public sealed record ExportRequest(string Folder, IReadOnlyList<string> Languages);

public sealed record ErrorResponse(IReadOnlyList<Issue> Errors, GitStatus? Git = null);

namespace Icd.Host.Git;

/// <summary>What the tool does when the user opens a project.</summary>
public enum OpenDecision
{
    Open,
    Confirm,
    Refuse,
}

public enum GitCheckResult
{
    Ok,
    NotARepository,
    GitMissing,
    Failed,
}

/// <summary>The local Git state of a project folder.</summary>
/// <param name="Branch">Branch name, or null if no branch is checked out.</param>
/// <param name="Behind">Upstream commits that are missing locally, as of the last fetch.</param>
/// <param name="LastFetch">Time of the last fetch, or null if there was none.</param>
/// <param name="Changed">Changed and untracked files, relative to the repository root.</param>
/// <param name="Conflicts">Files with an unresolved merge conflict.</param>
public sealed record GitStatus(
    GitCheckResult Result,
    string? Branch = null,
    int Ahead = 0,
    int Behind = 0,
    DateTimeOffset? LastFetch = null,
    IReadOnlyList<string>? Changed = null,
    IReadOnlyList<string>? Conflicts = null,
    string? Error = null)
{
    public bool IsBehind => Behind > 0;

    public OpenDecision Decision =>
        Result != GitCheckResult.Ok || Conflicts is { Count: > 0 } ? OpenDecision.Refuse
        : Changed is { Count: > 0 } || IsBehind ? OpenDecision.Confirm
        : OpenDecision.Open;
}

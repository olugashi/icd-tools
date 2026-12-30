using Icd.Core;
using Icd.Host.Git;

namespace Icd.Host.Projects;

public enum FailureKind
{
    /// <summary>The request or the content is not valid.</summary>
    Invalid,

    /// <summary>The request does not fit the current state, for example because the files changed on disk.</summary>
    Conflict,
}

/// <summary>A value, or the reasons why there is none.</summary>
/// <param name="Git">The Git state, if it is the reason.</param>
public sealed record Outcome<T>(T? Value, IReadOnlyList<Issue> Errors, FailureKind Kind = FailureKind.Invalid, GitStatus? Git = null)
    where T : class
{
    public static implicit operator Outcome<T>(T value) => new(value, []);

    public static Outcome<T> Fail(params IReadOnlyList<Issue> errors) => new(null, errors);

    public static Outcome<T> Conflict(Issue reason) => new(null, [reason], FailureKind.Conflict);

    /// <summary>The same failure, for a method that returns another type.</summary>
    public Outcome<TOther> Failure<TOther>() where TOther : class => new(null, Errors, Kind, Git);
}

using Icd.Core;

namespace Icd.Host.Projects;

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

    /// <summary>The same failure, for a method that returns another type.</summary>
    public Outcome<TOther> Failure<TOther>() where TOther : class => new(null, Errors, Kind);
}

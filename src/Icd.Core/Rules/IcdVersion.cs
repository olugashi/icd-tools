using Icd.Core.Projects;

namespace Icd.Core.Rules;

/// <summary>A semantic version with three numbers.</summary>
public sealed record IcdVersion(int Major, int Minor, int Patch) : IComparable<IcdVersion>
{
    public static IcdVersion? TryParse(string text)
    {
        var parts = text.Split('.');
        return ProjectFile.IsVersion(text)
            && int.TryParse(parts[0], out var major) && int.TryParse(parts[1], out var minor) && int.TryParse(parts[2], out var patch)
            ? new IcdVersion(major, minor, patch)
            : null;
    }

    /// <summary>Suggests the next version for a set of changes.</summary>
    public IcdVersion Next(IEnumerable<Change> changes) => changes.Select(c => c.Impact).DefaultIfEmpty().Max() switch
    {
        Impact.Breaking => new IcdVersion(Major + 1, 0, 0),
        Impact.Addition => new IcdVersion(Major, Minor + 1, 0),
        _ => new IcdVersion(Major, Minor, Patch + 1),
    };

    /// <summary>Checks a version chosen by the user. Returns null if it is allowed.</summary>
    public Issue? CheckNext(IcdVersion next, IEnumerable<Change> changes)
    {
        if (next.CompareTo(this) <= 0)
        {
            return new Issue("version.not_newer", "version", ToString());
        }

        return next.Major == Major && changes.Any(c => c.Impact == Impact.Breaking)
            ? new Issue("version.major_required", "version", $"{Major + 1}.0.0")
            : null;
    }

    public int CompareTo(IcdVersion? other) =>
        other is null ? 1 : (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}

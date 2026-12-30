using System.Text.RegularExpressions;

namespace Icd.Core.Export;

/// <summary>The names of the exported packages. They follow from the name of the project.</summary>
/// <param name="CSharp">Package and root namespace, such as <c>GroundStation.Icd</c>.</param>
/// <param name="PythonPackage">Import name, such as <c>ground_station_icd</c>.</param>
/// <param name="PythonDistribution">Name for <c>pip</c>, such as <c>ground-station-icd</c>.</param>
public sealed partial record ExportNames(string CSharp, string PythonPackage, string PythonDistribution)
{
    /// <summary>Returns null if the project name does not start with an English letter.</summary>
    public static ExportNames? From(string projectName)
    {
        if (!Start().IsMatch(projectName))
        {
            return null;
        }

        var words = Word().Matches(projectName).Select(m => m.Value).ToList();
        var lower = words.Select(w => w.ToLowerInvariant()).ToList();
        return new ExportNames(
            string.Concat(words.Select(w => char.ToUpperInvariant(w[0]) + w[1..])) + ".Icd",
            string.Join('_', lower) + "_icd",
            string.Join('-', lower) + "-icd");
    }

    [GeneratedRegex(@"\A\s*[A-Za-z]")]
    private static partial Regex Start();

    [GeneratedRegex("[A-Za-z0-9]+")]
    private static partial Regex Word();
}

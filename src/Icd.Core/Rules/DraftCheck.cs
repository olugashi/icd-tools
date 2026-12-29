using Icd.Core.Model;
using Icd.Core.Proto;

namespace Icd.Core.Rules;

/// <summary>Everything that the user must know about a draft before it is saved or published.</summary>
/// <param name="Draft">The draft with assigned numbers and retired members.</param>
/// <param name="Previews">The resulting <c>.proto</c> text by module path.</param>
/// <param name="Changes">Changes since the last published version.</param>
public sealed record DraftCheck(
    IcdDraft Draft, IReadOnlyList<Issue> Errors, IReadOnlyList<Issue> Warnings, IReadOnlyDictionary<string, string> Previews,
    IReadOnlyList<Change> Changes, string SuggestedVersion)
{
    /// <param name="published">The modules of the last published version, or null.</param>
    /// <param name="version">The current version of the project.</param>
    public static DraftCheck Run(IcdDraft draft, IReadOnlyList<IcdModule>? published, string version)
    {
        var complete = Normalizer.Normalize(draft, published);
        var validation = Validator.Validate(complete);
        var types = new TypeIndex(complete.Modules);
        var changes = published is null ? [] : Comparison.Compare(published, complete.Modules);
        return new DraftCheck(
            complete, validation.Errors, validation.Warnings,
            complete.Modules.DistinctBy(m => m.Path).ToDictionary(m => m.Path, m => ProtoWriter.Write(m, types)),
            changes,
            published is null || changes.Count == 0 ? version : IcdVersion.TryParse(version)?.Next(changes).ToString() ?? version);
    }
}

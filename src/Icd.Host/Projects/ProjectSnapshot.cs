using Icd.Core;
using Icd.Core.Model;

namespace Icd.Host.Projects;

/// <summary>A project as it is on disk.</summary>
/// <param name="Published">The modules of the last published version, or null.</param>
/// <param name="Revision">Identifies the content of all project files.</param>
public sealed record ProjectSnapshot(
    string Directory, string Version, IcdDraft Draft, IReadOnlyList<IcdModule>? Published, string Revision, IReadOnlyList<Issue> Warnings);

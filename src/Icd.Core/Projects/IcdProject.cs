namespace Icd.Core.Projects;

/// <summary>The content of an <c>icd.json</c> file.</summary>
public sealed record IcdProject(string Name, string Version, IReadOnlyList<ModuleEntry> Modules);

/// <summary>A module listed in <c>icd.json</c>.</summary>
/// <param name="Path">Path relative to <c>icd.json</c>, with forward slashes.</param>
public sealed record ModuleEntry(string Name, string Path, string? Owner);

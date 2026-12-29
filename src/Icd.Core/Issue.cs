namespace Icd.Core;

/// <summary>A problem found in a project. The UI turns the code and parameters into text.</summary>
/// <param name="Code">Stable code, such as <c>project.module_missing</c>.</param>
/// <param name="Location">Property, file or field that caused the problem.</param>
/// <param name="Parameters">Values for the message text.</param>
public sealed record Issue(string Code, string Location, params string[] Parameters);

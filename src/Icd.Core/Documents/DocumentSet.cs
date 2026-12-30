using System.Globalization;
using System.Text;
using Icd.Core.Model;

namespace Icd.Core.Documents;

/// <summary>The messages of one module, for a document.</summary>
public sealed record DocumentModule(string Name, string Title, IReadOnlyList<DocumentMessage> Messages);

/// <summary>One document: the messages of one module, or of all modules.</summary>
/// <param name="FileName">The name without an extension.</param>
/// <param name="AllModules">The file name of the document with all modules, or null if this is that document.</param>
public sealed record IcdDocument(
    string FileName, string ProjectTitle, string Version, string Title, string Source, IReadOnlyList<DocumentModule> Modules, string? AllModules)
{
    public string Heading => $"{ProjectTitle} {Version} - {Title}";
}

/// <summary>Creates the documents that describe a published version: one for each module, and one for all of them.</summary>
public static class DocumentSet
{
    /// <summary>
    /// A module without messages gets no document, because its structures appear inside the messages that use them.
    /// Without any message, the result is empty.
    /// </summary>
    public static IReadOnlyList<IcdDocument> Create(string project, string version, IReadOnlyList<IcdModule> modules, DateOnly created)
    {
        var tree = new MessageTree(modules);
        var content = modules
            .Select(m => new DocumentModule(m.Name, TitleOf(m.Name), tree.MessagesOf(m)))
            .Where(m => m.Messages.Count > 0)
            .ToList();
        if (content.Count == 0)
        {
            return [];
        }

        var title = project.Split(' ').Contains("ICD", StringComparer.OrdinalIgnoreCase) ? project : $"{project} ICD";
        // A module can have the name "merged" too.
        var merged = $"ICD-{version}-{(content.Any(m => m.Name.Equals("merged", StringComparison.OrdinalIgnoreCase)) ? "all-modules" : "merged")}";
        return
        [
            .. content.Select(m => Document($"ICD-{version}-{m.Name}", m.Title, [m], merged)),
            Document(merged, "All modules", content, null),
        ];

        IcdDocument Document(string file, string name, IReadOnlyList<DocumentModule> part, string? all) => new(
            file, title, version, name,
            $"Source: {project} {version}. Generated {created.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}. Messages: {part.Sum(m => m.Messages.Count)}.",
            part, all);
    }

    /// <summary>Converts <c>fuel_tank</c> to <c>Fuel Tank</c>.</summary>
    private static string TitleOf(string name)
    {
        var result = new StringBuilder();
        foreach (var word in name.Split('_', '-', '.').Where(w => w != ""))
        {
            result.Append(result.Length > 0 ? " " : "").Append(char.ToUpperInvariant(word[0])).Append(word[1..]);
        }

        return result.Length > 0 ? result.ToString() : name;
    }
}

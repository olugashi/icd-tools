using System.Collections.Concurrent;
using System.Text;
using Icd.Core;
using Icd.Core.Documents;
using Icd.Host.Tools;

namespace Icd.Host.Projects;

/// <param name="Folder">The full path of the folder with the documents.</param>
/// <param name="Files">The names of the files.</param>
/// <param name="Warnings">The reasons why some PDF files are missing.</param>
public sealed record DocumentResult(string Folder, IReadOnlyList<string> Files, IReadOnlyList<Issue> Warnings);

/// <summary>
/// Writes the documents of the published version into the project: HTML, Word and PDF, for each module and for all
/// modules together. The names contain the version, so the documents of earlier versions stay.
/// </summary>
public sealed class DocumentStore(IPdfPrinter printer)
{
    public const string FolderName = "documents";

    /// <summary>Each browser needs much memory, so only a few run at the same time.</summary>
    private const int PrintersAtOnce = 3;

    public async Task<Outcome<DocumentResult>> CreateAsync(ProjectSnapshot project, CancellationToken cancellationToken)
    {
        if (project.Published is null)
        {
            return Outcome<DocumentResult>.Fail(new Issue("documents.not_published", ""));
        }

        var documents = DocumentSet.Create(project.Draft.Name, project.Version, project.Published, DateOnly.FromDateTime(DateTime.Now));
        if (documents.Count == 0)
        {
            return Outcome<DocumentResult>.Fail(new Issue("documents.no_messages", ""));
        }

        var files = new ConcurrentDictionary<string, byte[]>();
        var warnings = new ConcurrentBag<Issue>();
        if (!printer.IsAvailable)
        {
            warnings.Add(new Issue("documents.no_browser", ""));
        }

        var options = new ParallelOptions { MaxDegreeOfParallelism = PrintersAtOnce, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(documents, options, async (document, token) =>
        {
            var html = HtmlDocument.Write(document);
            files[$"{document.FileName}.html"] = Encoding.UTF8.GetBytes(html);
            files[$"{document.FileName}.docx"] = WordDocument.Write(document);
            if (printer.IsAvailable)
            {
                var name = $"{document.FileName}.pdf";
                var (pdf, problem) = await printer.PrintAsync(html, name, token);
                if (pdf is not null)
                {
                    files[name] = pdf;
                }

                if (problem is not null)
                {
                    warnings.Add(problem);
                }
            }
        });

        var names = files.Keys.Order(StringComparer.Ordinal).ToList();
        var transaction = new FileTransaction(project.Directory);
        foreach (var name in names)
        {
            transaction.Write($"{FolderName}/{name}", files[name]);
        }

        transaction.Commit();
        return new DocumentResult(
            Path.Combine(project.Directory, FolderName), names, [.. warnings.OrderBy(w => w.Location, StringComparer.Ordinal)]);
    }
}

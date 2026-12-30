using Icd.Core;

namespace Icd.Host.Tools;

/// <summary>Prints HTML files. Tests replace it, because it needs a browser.</summary>
public interface IPdfPrinter
{
    /// <summary>A browser was found, so that files can be printed.</summary>
    bool IsAvailable { get; }

    /// <summary>Prints one HTML file. Returns the reason if it fails.</summary>
    /// <param name="name">The name of the PDF file, for the issue.</param>
    Task<(byte[]? Pdf, Issue? Problem)> PrintAsync(string html, string name, CancellationToken cancellationToken);
}

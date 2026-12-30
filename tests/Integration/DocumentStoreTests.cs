using System.Text;
using Icd.Core;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Requirement ICD-040.</summary>
public sealed class DocumentStoreTests : IDisposable
{
    private readonly TestProject _project = TestProject.FromExample();

    public void Dispose() => _project.Dispose();

    [Fact]
    public async Task Published_version_gets_three_files_for_each_document()
    {
        var project = await _project.LoadAsync();
        project = await _project.SaveAsync(project, TestProject.Edit(project.Draft, m => m with { Comment = "Later change" }, "navigation"));

        var result = (await new DocumentStore(new PrinterDouble()).CreateAsync(project, default)).Value!;

        Assert.Equal(
            ["ICD-1.0.0-merged.docx", "ICD-1.0.0-merged.html", "ICD-1.0.0-merged.pdf",
             "ICD-1.0.0-navigation.docx", "ICD-1.0.0-navigation.html", "ICD-1.0.0-navigation.pdf"],
            result.Files);
        Assert.Empty(result.Warnings);
        Assert.Contains("PositionReport", _project.Read("documents/ICD-1.0.0-navigation.html"));
        Assert.DoesNotContain("Later change", _project.Read("documents/ICD-1.0.0-navigation.html"));
        Assert.Equal(project.Revision, (await _project.LoadAsync()).Revision);
    }

    [Fact]
    public async Task Missing_browser_and_failed_print_keep_the_other_files()
    {
        var project = await _project.LoadAsync();

        var missing = (await new DocumentStore(new BrowserPrinter(null)).CreateAsync(project, default)).Value!;
        var failed = (await new DocumentStore(new BrowserPrinter(Path.Combine(_project.Root, "none"))).CreateAsync(project, default)).Value!;

        Assert.Equal("documents.no_browser", Assert.Single(missing.Warnings).Code);
        Assert.Equal(["ICD-1.0.0-merged.pdf", "ICD-1.0.0-navigation.pdf"], failed.Warnings.Select(w => w.Location));
        Assert.Equal(4, missing.Files.Count);
        Assert.Equal(4, failed.Files.Count);
    }

    [Fact]
    public async Task Documents_of_an_earlier_version_stay()
    {
        var project = await _project.LoadAsync();
        var store = new DocumentStore(new PrinterDouble());
        await store.CreateAsync(project, default);

        await store.CreateAsync(project with { Version = "1.1.0" }, default);

        Assert.Equal(12, Directory.GetFiles(Path.Combine(_project.Root, DocumentStore.FolderName)).Length);
    }

    [Fact]
    public async Task Project_without_a_published_version_is_refused()
    {
        var project = await _project.LoadAsync();

        var result = await new DocumentStore(new PrinterDouble()).CreateAsync(project with { Published = null }, default);

        Assert.Equal("documents.not_published", Assert.Single(result.Errors).Code);
    }

    /// <summary>The build servers have a browser. A computer without one skips the check.</summary>
    [Fact]
    public async Task Browser_of_the_computer_creates_a_pdf_file()
    {
        var printer = new BrowserPrinter(BrowserPrinter.Locate(Environment.GetEnvironmentVariable("PROTO_ICD_BROWSER")));
        if (!printer.IsAvailable)
        {
            return;
        }

        var (pdf, problem) = await printer.PrintAsync("<!DOCTYPE html><title>Test</title><p>Hello", "test.pdf", default);

        Assert.True(problem is null, string.Join(' ', problem?.Parameters ?? []));
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf!, 0, 5));
    }

    private sealed class PrinterDouble : IPdfPrinter
    {
        public bool IsAvailable => true;

        public Task<(byte[]? Pdf, Issue? Problem)> PrintAsync(string html, string name, CancellationToken cancellationToken) =>
            Task.FromResult<(byte[]?, Issue?)>((Encoding.ASCII.GetBytes("%PDF-"), null));
    }
}

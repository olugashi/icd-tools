using Icd.Host.Tools;

namespace Icd.Host.Tests;

public sealed class BrowserPrinterTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("icd-tools-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Waits_for_a_browser_that_continues_after_its_first_process_ended()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // The browser of this test is a shell script.
        }

        var printer = new BrowserPrinter(Script("(sleep 1; printf '%%PDF-1.4 part' > \"$file\"; sleep 1; printf ' end %%%%EOF' >> \"$file\") >/dev/null 2>&1 &"));

        var (pdf, problem) = await printer.PrintAsync("<p>", "a.pdf", CancellationToken.None);

        Assert.Null(problem);
        Assert.Equal("%PDF-1.4 part end %%EOF"u8.ToArray(), pdf);
    }

    [Fact]
    public async Task Failed_browser_is_reported_with_its_message()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // The browser of this test is a shell script.
        }

        var (pdf, problem) = await new BrowserPrinter(Script("echo broken >&2; exit 3")).PrintAsync("<p>", "a.pdf", CancellationToken.None);

        Assert.Null(pdf);
        Assert.Contains("ended with code 3. broken", problem!.Parameters[0]);
    }

    /// <summary>Creates a program that knows the file to print to as <c>$file</c>.</summary>
    private string Script(string body)
    {
        var path = Path.Combine(_folder, "browser.sh");
        File.WriteAllText(path, "#!/bin/sh\nfor a in \"$@\"; do case $a in --print-to-pdf=*) file=${a#--print-to-pdf=};; esac; done\n" + body + "\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}

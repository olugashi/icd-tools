using System.ComponentModel;
using System.Text;
using Icd.Core;

namespace Icd.Host.Tools;

/// <summary>
/// Prints with the browser of the computer, in the background and with an empty profile.
/// Edge is a part of Windows, so proto-icd does not need to contain a PDF library.
/// </summary>
/// <param name="executable">The browser, or null if there is none.</param>
public sealed class BrowserPrinter(string? executable) : IPdfPrinter
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>The time for a browser that continues in another process after the first one ended.</summary>
    private static readonly TimeSpan ExtraTime = TimeSpan.FromSeconds(20);

    public bool IsAvailable => executable is not null;

    /// <summary>Finds Edge, Chrome or Chromium.</summary>
    public static string? Locate(string? configured)
    {
        if (!string.IsNullOrEmpty(configured))
        {
            return configured;
        }

        string[] candidates = OperatingSystem.IsWindows()
            ? [.. from product in new[] { @"Microsoft\Edge\Application\msedge.exe", @"Google\Chrome\Application\chrome.exe" }
                  from folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData }
                  select Path.Combine(Environment.GetFolderPath(folder), product)]
            : [.. from name in new[] { "microsoft-edge", "google-chrome", "chromium", "chromium-browser" }
                  from folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                  select Path.Combine(folder, name)];
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>The end of the messages of the browser is enough to find the cause.</summary>
    private string Reason(ProcessResult result)
    {
        var text = (result.Output + "\n" + result.Error).Trim();
        return $"{Path.GetFileName(executable)} ended with code {result.ExitCode}. {(text.Length > 1000 ? text[^1000..] : text)}".TrimEnd();
    }

    /// <summary>Reads the file when it is complete. Returns null if it is not there in time.</summary>
    private static async Task<byte[]?> ReadAsync(string file, TimeSpan time, CancellationToken cancellationToken)
    {
        var end = DateTime.UtcNow + time;
        while (true)
        {
            try
            {
                var content = await File.ReadAllBytesAsync(file, cancellationToken);
                if (content.AsSpan(Math.Max(0, content.Length - 32)).IndexOf("%%EOF"u8) >= 0)
                {
                    return content;
                }
            }
            catch (IOException)
            {
                // The file does not exist yet, or the browser is still writing it.
            }

            if (DateTime.UtcNow >= end)
            {
                return null;
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    public async Task<(byte[]? Pdf, Issue? Problem)> PrintAsync(string html, string name, CancellationToken cancellationToken)
    {
        if (executable is null)
        {
            return (null, new Issue("documents.no_browser", ""));
        }

        var directory = Directory.CreateTempSubdirectory("proto-icd-pdf-").FullName;
        try
        {
            var source = Path.Combine(directory, "document.html");
            var target = Path.Combine(directory, "document.pdf");
            await File.WriteAllTextAsync(source, html, new UTF8Encoding(false), cancellationToken);
            var result = await ProcessRunner.RunAsync(
                executable, directory,
                [
                    "--headless", "--disable-gpu", "--no-first-run", "--disable-extensions", "--disable-sync",
                    // The product must not use the network. A browser contacts its maker unless this is off.
                    "--disable-background-networking", "--disable-component-update", "--host-resolver-rules=MAP * ~NOTFOUND",
                    // On some computers Edge starts itself again, and the first process ends before anything is printed.
                    "--edge-skip-compat-layer-relaunch",
                    $"--user-data-dir={Path.Combine(directory, "profile")}",
                    "--no-pdf-header-footer", $"--print-to-pdf={target}", new Uri(source).AbsoluteUri,
                ],
                new Dictionary<string, string>(), Timeout, cancellationToken);
            return await ReadAsync(target, result.ExitCode == 0 ? ExtraTime : TimeSpan.Zero, cancellationToken) is { } pdf
                ? (pdf, null)
                : (null, new Issue("documents.pdf_failed", name, Reason(result)));
        }
        catch (Win32Exception e)
        {
            return (null, new Issue("documents.pdf_failed", name, e.Message));
        }
        catch (TimeoutException e)
        {
            return (null, new Issue("documents.pdf_failed", name, e.Message));
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The browser can hold a file for a moment. The operating system cleans the temporary folder.
            }
        }
    }
}

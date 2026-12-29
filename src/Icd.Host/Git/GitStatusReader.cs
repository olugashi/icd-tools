using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Icd.Host.Git;

/// <summary>Reads the local Git state of a folder. It never changes the repository.</summary>
public sealed class GitStatusReader(string gitExecutable = "git", TimeSpan? timeout = null)
{
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(30);

    public async Task<GitStatus> ReadAsync(string directory, CancellationToken cancellationToken = default)
    {
        try
        {
            var inside = await RunAsync(directory, cancellationToken, "rev-parse", "--is-inside-work-tree");
            if (inside.ExitCode != 0)
            {
                return inside.Error.Contains("not a git repository", StringComparison.OrdinalIgnoreCase)
                    ? new GitStatus(GitCheckResult.NotARepository)
                    : new GitStatus(GitCheckResult.Failed, Error: inside.Error.Trim());
            }

            var status = await RunAsync(
                directory, cancellationToken,
                "status", "--porcelain=v2", "--branch", "--untracked-files=all", "-z", "--", ".");
            if (status.ExitCode != 0)
            {
                return new GitStatus(GitCheckResult.Failed, Error: status.Error.Trim());
            }

            var fetchHead = await RunAsync(directory, cancellationToken, "rev-parse", "--git-path", "FETCH_HEAD");
            return Parse(status.Output) with { LastFetch = ReadTime(directory, fetchHead) };
        }
        catch (Win32Exception)
        {
            return Directory.Exists(directory)
                ? new GitStatus(GitCheckResult.GitMissing)
                : new GitStatus(GitCheckResult.Failed, Error: $"Folder not found: {directory}");
        }
        catch (TimeoutException e)
        {
            return new GitStatus(GitCheckResult.Failed, Error: e.Message);
        }
    }

    internal static GitStatus Parse(string output)
    {
        string? branch = null;
        int ahead = 0, behind = 0;
        List<string> changed = [], conflicts = [];
        var records = output.Split('\0', StringSplitOptions.RemoveEmptyEntries);

        for (var i = 0; i < records.Length; i++)
        {
            var record = records[i];
            if (record.StartsWith("# branch.head ", StringComparison.Ordinal))
            {
                var head = record["# branch.head ".Length..];
                branch = head == "(detached)" ? null : head;
            }
            else if (record.StartsWith("# branch.ab ", StringComparison.Ordinal))
            {
                var parts = record.Split(' ');
                ahead = int.Parse(parts[2].AsSpan(1));
                behind = int.Parse(parts[3].AsSpan(1));
            }
            else if (record.StartsWith("1 ", StringComparison.Ordinal))
            {
                changed.Add(record.Split(' ', 9)[8]);
            }
            else if (record.StartsWith("2 ", StringComparison.Ordinal))
            {
                changed.Add(record.Split(' ', 10)[9]);
                i++; // The next record is the original path of the renamed file.
            }
            else if (record.StartsWith("u ", StringComparison.Ordinal))
            {
                conflicts.Add(record.Split(' ', 11)[10]);
            }
            else if (record.StartsWith("? ", StringComparison.Ordinal))
            {
                changed.Add(record[2..]);
            }
        }

        return new GitStatus(GitCheckResult.Ok, branch, ahead, behind, null, changed, conflicts);
    }

    private static DateTimeOffset? ReadTime(string directory, GitResult fetchHead)
    {
        var path = Path.Combine(directory, fetchHead.Output.TrimEnd('\r', '\n'));
        return fetchHead.ExitCode == 0 && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
    }

    private async Task<GitResult> RunAsync(string directory, CancellationToken cancellationToken, params string[] arguments)
    {
        var start = new ProcessStartInfo(gitExecutable)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        // Do not refresh the index, and do not run a program named in the repository's configuration.
        foreach (var argument in (string[])["--no-optional-locks", "-c", "core.fsmonitor=false", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["LC_ALL"] = "C";
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";

        using var process = Process.Start(start)!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return new GitResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException($"Git did not finish within {_timeout.TotalSeconds} seconds.");
        }
    }

    private sealed record GitResult(int ExitCode, string Output, string Error);
}

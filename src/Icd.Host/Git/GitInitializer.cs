using System.ComponentModel;
using Icd.Core;
using Icd.Host.Tools;

namespace Icd.Host.Git;

/// <summary>Creates the repository of a new project. This is the only change that the tool makes with Git.</summary>
public sealed class GitInitializer(string gitExecutable = "git")
{
    /// <summary>Creates a repository in an existing folder. Returns null, or the reason why it failed.</summary>
    public async Task<Issue?> CreateAsync(string directory, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync(
                gitExecutable, directory, ["-c", "init.defaultBranch=main", "init", "--quiet"],
                new Dictionary<string, string> { ["LC_ALL"] = "C", ["GIT_TERMINAL_PROMPT"] = "0" },
                TimeSpan.FromSeconds(30), cancellationToken);
            return result.ExitCode == 0 ? null : new Issue("git.failed", "", result.Error.Trim());
        }
        catch (Win32Exception)
        {
            return new Issue("git.missing", "");
        }
        catch (TimeoutException e)
        {
            return new Issue("git.failed", "", e.Message);
        }
    }
}

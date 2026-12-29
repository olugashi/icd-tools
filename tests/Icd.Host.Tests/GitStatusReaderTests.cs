using System.Diagnostics;
using Icd.Host.Git;

namespace Icd.Host.Tests;

/// <summary>Requirement ICD-002. These tests need Git on the PATH.</summary>
public sealed class GitStatusReaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("icd-git-").FullName;
    private readonly string _clone;
    private readonly string _project;

    public GitStatusReaderTests()
    {
        var origin = Path.Combine(_root, "origin.git");
        _clone = Path.Combine(_root, "clone");
        _project = Path.Combine(_clone, "project");
        Git(_root, "init", "--quiet", "--bare", "--initial-branch=main", origin);
        Git(_root, "clone", "--quiet", origin, _clone);
        Git(_clone, "checkout", "--quiet", "-B", "main");
        Write(_project, "a.proto", "1");
        Write(Path.Combine(_clone, "other"), "b.proto", "1");
        Commit(_clone, "first");
        Git(_clone, "push", "--quiet", "--set-upstream", "origin", "main");
    }

    public void Dispose()
    {
        // Git marks object files as read only, which blocks deletion on Windows.
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Git_of_the_user_comes_before_the_included_copy()
    {
        var name = OperatingSystem.IsWindows() ? "git.exe" : "git";
        var user = Path.Combine(_root, "user");
        var package = Path.Combine(_root, "package");
        var included = Path.Combine(package, "tools", "git", "cmd");
        Write(user, name, "");
        Write(included, name, "");
        var path = $"relative{Path.PathSeparator}{Path.Combine(_root, "missing")}{Path.PathSeparator}";

        Assert.Equal(Path.Combine(user, name), GitStatusReader.Locate(path + user, package));
        Assert.Equal(Path.Combine(included, name), GitStatusReader.Locate(path, package));
        Assert.Equal(name, GitStatusReader.Locate(null, _root));
    }

    [Fact]
    public async Task Clean_project_opens()
    {
        var status = await new GitStatusReader().ReadAsync(_project);

        Assert.Equal(GitCheckResult.Ok, status.Result);
        Assert.Equal("main", status.Branch);
        Assert.Equal(OpenDecision.Open, status.Decision);
    }

    [Fact]
    public async Task Uncommitted_changes_need_confirmation()
    {
        Write(_project, "a.proto", "2");
        Write(_project, "new file \u00e9.proto", "1");

        var status = await new GitStatusReader().ReadAsync(_project);

        Assert.Equal(["project/a.proto", "project/new file \u00e9.proto"], status.Changed!);
        Assert.Equal(OpenDecision.Confirm, status.Decision);
    }

    [Fact]
    public async Task Renamed_file_is_reported_once_with_its_new_name()
    {
        Git(_project, "mv", "a.proto", "c.proto");

        var status = await new GitStatusReader().ReadAsync(_project);

        Assert.Equal(["project/c.proto"], status.Changed!);
    }

    [Fact]
    public async Task Changes_in_other_folders_are_ignored()
    {
        Write(Path.Combine(_clone, "other"), "b.proto", "2");

        Assert.Equal(OpenDecision.Open, (await new GitStatusReader().ReadAsync(_project)).Decision);
    }

    [Fact]
    public async Task Remote_change_is_known_only_after_fetch()
    {
        PushFromAnotherClone("2");
        var before = await new GitStatusReader().ReadAsync(_project);
        Git(_clone, "fetch", "--quiet");
        var after = await new GitStatusReader().ReadAsync(_project);

        Assert.False(before.IsBehind);
        Assert.Null(before.LastFetch);
        Assert.Equal(1, after.Behind);
        Assert.NotNull(after.LastFetch);
        Assert.Equal(OpenDecision.Confirm, after.Decision);
    }

    [Fact]
    public async Task Merge_conflict_is_refused()
    {
        PushFromAnotherClone("2");
        Write(_project, "a.proto", "3");
        Commit(_clone, "local");
        Git(_clone, "fetch", "--quiet");
        Git(_clone, expectSuccess: false, "merge", "origin/main");

        var status = await new GitStatusReader().ReadAsync(_project);

        Assert.Equal(["project/a.proto"], status.Conflicts!);
        Assert.Equal(OpenDecision.Refuse, status.Decision);
    }

    [Fact]
    public async Task Folder_outside_git_is_refused()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "plain")).FullName;

        var status = await new GitStatusReader().ReadAsync(folder);

        Assert.Equal(GitCheckResult.NotARepository, status.Result);
        Assert.Equal(OpenDecision.Refuse, status.Decision);
    }

    [Fact]
    public async Task Missing_git_is_reported()
    {
        var status = await new GitStatusReader("no-such-git-executable").ReadAsync(_project);

        Assert.Equal(GitCheckResult.GitMissing, status.Result);
    }

    [Fact]
    public async Task Check_does_not_change_the_repository()
    {
        // A new timestamp with the same content would make a normal "git status" rewrite the index.
        File.SetLastWriteTimeUtc(Path.Combine(_project, "a.proto"), DateTime.UtcNow.AddMinutes(-5));
        var before = Snapshot();

        await new GitStatusReader().ReadAsync(_project);

        Assert.Equal(before, Snapshot());
    }

    private string[] Snapshot() =>
        Directory.EnumerateFiles(Path.Combine(_clone, ".git"), "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(f => $"{f} {File.GetLastWriteTimeUtc(f).Ticks} {Convert.ToHexString(File.ReadAllBytes(f))}")
            .ToArray();

    private void PushFromAnotherClone(string content)
    {
        var other = Path.Combine(_root, "colleague");
        Git(_root, "clone", "--quiet", "--branch", "main", Path.Combine(_root, "origin.git"), other);
        Write(Path.Combine(other, "project"), "a.proto", content);
        Commit(other, "remote");
        Git(other, "push", "--quiet");
    }

    private static void Write(string directory, string name, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), content);
    }

    private static void Commit(string directory, string message)
    {
        Git(directory, "add", "--all");
        Git(directory, "commit", "--quiet", "--message", message);
    }

    private static void Git(string directory, params string[] arguments) => Git(directory, true, arguments);

    private static void Git(string directory, bool expectSuccess, params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = directory, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in (string[])["-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (expectSuccess && process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', arguments)}: {error.Result}");
        }
    }
}

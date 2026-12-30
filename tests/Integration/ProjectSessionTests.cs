using Icd.Host.Git;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-002 and ICD-004, with Git states that are slow to create with Git.</summary>
public sealed class ProjectSessionTests : IDisposable
{
    private readonly TestProject _project = TestProject.FromExample();
    private readonly CompilerDouble _compiler = new();

    public void Dispose() => _project.Dispose();

    public static IEnumerable<object[]> States() =>
    [
        [new GitStatus(GitCheckResult.Ok, Behind: 2), "git.confirm", true],
        [new GitStatus(GitCheckResult.Ok, Changed: ["a.proto"]), "git.confirm", true],
        [new GitStatus(GitCheckResult.Ok, Conflicts: ["a.proto"]), "git.conflict", false],
        [new GitStatus(GitCheckResult.GitMissing), "git.missing", false],
        [new GitStatus(GitCheckResult.Failed, Error: "x"), "git.failed", false],
    ];

    [Theory]
    [MemberData(nameof(States))]
    public async Task Git_state_decides_if_a_confirmation_is_enough(GitStatus status, string code, bool opensAfterConfirmation)
    {
        var session = Session(status);

        var first = await session.OpenAsync(_project.Root, confirmed: false, default);
        Assert.Null(session.OpenDirectory);
        var second = await session.OpenAsync(_project.Root, confirmed: true, default);

        Assert.Equal(FailureKind.Conflict, first.Kind);
        Assert.Equal(code, Assert.Single(first.Errors).Code);
        Assert.Equal(status, first.Git);
        Assert.Equal(opensAfterConfirmation, second.Value is not null);
        Assert.Equal(opensAfterConfirmation ? _project.Root : null, session.OpenDirectory);
    }

    [Fact]
    public async Task Nothing_works_without_an_open_project()
    {
        var session = Session(new GitStatus(GitCheckResult.Ok));
        await session.OpenAsync(_project.Root, confirmed: false, default);
        session.Close();

        var result = await session.ReloadAsync(default);

        Assert.Equal(FailureKind.Conflict, result.Kind);
        Assert.Equal("project.none_open", Assert.Single(result.Errors).Code);
        Assert.Equal("project.none_open", Assert.Single((await session.ExportOptionsAsync(default)).Errors).Code);
    }

    [Fact]
    public async Task Operations_on_the_files_run_one_at_a_time()
    {
        var session = Session(new GitStatus(GitCheckResult.Ok));
        await session.OpenAsync(_project.Root, confirmed: false, default);

        await Task.WhenAll(session.ReloadAsync(default), session.ReloadAsync(default), session.ReloadAsync(default));

        Assert.Equal(1, _compiler.MostRunning);
    }

    private ProjectSession Session(GitStatus status) =>
        new(new ProjectStore(_compiler), new DocumentStore(new BrowserPrinter(null)), new GitDouble(status), new SettingsFile(Path.Combine(_project.Root, "settings.json")));

    private sealed class GitDouble(GitStatus status) : IGitStatusReader
    {
        public Task<GitStatus> ReadAsync(string directory, CancellationToken cancellationToken = default) => Task.FromResult(status);
    }
}

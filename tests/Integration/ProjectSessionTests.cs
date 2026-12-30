using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Requirement ICD-004.</summary>
public sealed class ProjectSessionTests : IDisposable
{
    private readonly TestProject _project = TestProject.FromExample();
    private readonly CompilerDouble _compiler = new();

    public void Dispose() => _project.Dispose();

    [Fact]
    public async Task Nothing_works_without_an_open_project()
    {
        var session = Session();
        await session.OpenAsync(_project.Root, default);
        session.Close();

        var result = await session.ReloadAsync(default);

        Assert.Equal(FailureKind.Conflict, result.Kind);
        Assert.Equal("project.none_open", Assert.Single(result.Errors).Code);
        Assert.Equal("project.none_open", Assert.Single((await session.ExportOptionsAsync(default)).Errors).Code);
    }

    [Fact]
    public async Task Operations_on_the_files_run_one_at_a_time()
    {
        var session = Session();
        await session.OpenAsync(_project.Root, default);

        await Task.WhenAll(session.ReloadAsync(default), session.ReloadAsync(default), session.ReloadAsync(default));

        Assert.Equal(1, _compiler.MostRunning);
    }

    private ProjectSession Session() =>
        new(new ProjectStore(_compiler), new DocumentStore(new BrowserPrinter(null)), new SettingsFile(Path.Combine(_project.Root, "settings.json")));
}

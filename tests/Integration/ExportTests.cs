using Icd.Core.Export;
using Icd.Host.Projects;

namespace Icd.Integration.Tests;

/// <summary>Requirement ICD-031.</summary>
public sealed class ExportTests : IDisposable
{
    private static readonly string[] Both = ["csharp", "python"];
    private readonly TestProject _project = TestProject.FromExample();
    private readonly string _target = Directory.CreateTempSubdirectory("icd-export-").FullName;

    public void Dispose()
    {
        _project.Dispose();
        Directory.Delete(_target, recursive: true);
    }

    [Fact]
    public async Task Export_uses_the_published_version_and_not_later_changes()
    {
        var project = await _project.LoadAsync();
        project = await _project.SaveAsync(project, TestProject.Edit(project.Draft, m => m with { Comment = "Later change" }, "navigation"));

        var result = ExportStore.Export(project, _target, Both);

        Assert.Equal("1.0.0", result.Value!.Version);
        Assert.Contains("<PackageId>GroundStation</PackageId>", Read("csharp/GroundStation.csproj"));
        Assert.Contains("<Version>1.0.0</Version>", Read("csharp/GroundStation.csproj"));
        Assert.DoesNotContain("Later change", Read("csharp/proto/navigation/v1/navigation.proto"));
        Assert.Contains("version=\"1.0.0\"", Read("python/setup.py"));
    }

    [Fact]
    public async Task Next_export_removes_old_files_and_keeps_files_of_the_user()
    {
        var project = await _project.LoadAsync();
        Assert.Empty(ExportStore.Export(project, _target, Both).Errors);
        File.WriteAllText(Path.Combine(_target, "csharp", "Directory.Build.props"), "mine");

        var smaller = project with { Version = "2.0.0", Published = [project.Published!.Single(m => m.Package == "common.v1")] };
        Assert.Empty(ExportStore.Export(smaller, _target, ["csharp"]).Errors);

        Assert.False(File.Exists(Path.Combine(_target, "csharp/proto/navigation/v1/navigation.proto")));
        Assert.Equal("mine", Read("csharp/Directory.Build.props"));
        Assert.True(File.Exists(Path.Combine(_target, "python/proto/ground_station_icd/navigation/v1/navigation.proto")));
    }

    [Fact]
    public async Task Edited_file_list_cannot_delete_a_file_outside_its_folder()
    {
        var project = await _project.LoadAsync();
        Assert.Empty(ExportStore.Export(project, _target, ["csharp"]).Errors);
        var outside = Path.Combine(_target, "important.txt");
        File.WriteAllText(outside, "keep");
        var manifest = Path.Combine(_target, "csharp", ExportStore.ManifestFile);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"README.md\"", "\"README.md\", \"../important.txt\""));

        ExportStore.Export(project, _target, ["csharp"]);

        Assert.True(File.Exists(outside));
    }

    [Fact]
    public async Task Folder_with_other_content_is_refused()
    {
        var project = await _project.LoadAsync();
        Directory.CreateDirectory(Path.Combine(_target, "csharp"));
        File.WriteAllText(Path.Combine(_target, "csharp", "Program.cs"), "mine");

        Assert.Equal("export.folder_in_use", Assert.Single(ExportStore.Export(project, _target, Both).Errors).Code);
        Assert.False(Directory.Exists(Path.Combine(_target, "python")));
        Assert.Equal("export.folder_in_project", Assert.Single(ExportStore.Export(project, Path.Combine(_project.Root, "proto"), Both).Errors).Code);
    }

    [Fact]
    public async Task Export_of_another_project_does_not_replace_the_first()
    {
        var project = await _project.LoadAsync();
        Assert.Empty(ExportStore.Export(project, _target, Both).Errors);

        var other = project with { Draft = project.Draft with { Name = "Other" } };

        Assert.Equal("export.other_project", Assert.Single(ExportStore.Export(other, _target, Both).Errors).Code);
    }

    [Fact]
    public async Task Project_without_a_published_version_is_refused()
    {
        var project = await _project.LoadAsync();

        Assert.Equal("export.not_published", Assert.Single(ExportStore.Source(project with { Published = null }).Errors).Code);
        Assert.Equal(Both, LanguageExport.All.Select(l => l.Id));
    }

    [Fact]
    public async Task Export_works_with_a_separator_at_the_end_of_the_folder()
    {
        var project = await _project.LoadAsync();

        var result = ExportStore.Export(project, _target + Path.DirectorySeparatorChar, Both);

        Assert.Equal(_target, result.Value!.Folder);
        Assert.True(File.Exists(Path.Combine(_target, "python", "setup.py")));
    }

    [Theory]
    [InlineData("export")]
    [InlineData("proto-export")]
    [InlineData("")]
    public async Task Folder_in_the_project_does_not_change_the_project(string folder)
    {
        var project = await _project.LoadAsync();

        var result = ExportStore.Export(project, Path.Combine(_project.Root, folder), Both);
        var after = await _project.LoadAsync();

        Assert.Empty(result.Errors);
        Assert.Equal(project.Revision, after.Revision);
        Assert.Empty(after.Warnings);
    }

    private string Read(string path) => File.ReadAllText(Path.Combine(_target, path));
}

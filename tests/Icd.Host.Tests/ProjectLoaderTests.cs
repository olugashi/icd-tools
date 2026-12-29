using Icd.Core.Proto;
using Icd.Host.Projects;

namespace Icd.Host.Tests;

/// <summary>Requirement ICD-001. The content of the file is covered by the tests of <c>ProjectFile</c>.</summary>
public sealed class ProjectLoaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("icd-loader-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Valid_project_loads_with_all_modules()
    {
        WriteModule("proto/common/v1/common.proto");
        WriteModule("proto/navigation/v1/navigation.proto");
        WriteModule(OptionsProto.ProjectPath);
        WriteProject(Json("""
            { "name": "common", "path": "proto/common/v1/common.proto", "owner": "System" },
            { "name": "navigation", "path": "proto/navigation/v1/navigation.proto" }
            """));

        var result = ProjectLoader.Load(_root);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
        Assert.Equal("Example", result.Project!.Name);
        Assert.Equal("1.2.3", result.Project.Version);
        Assert.Equal(["common", "navigation"], result.Project.Modules.Select(m => m.Name));
        Assert.Equal("System", result.Project.Modules[0].Owner);
        Assert.Null(result.Project.Modules[1].Owner);
    }

    [Fact]
    public void Missing_project_file_is_an_error()
    {
        AssertError("project.file_missing", "icd.json");
    }

    [Fact]
    public void Listed_module_that_does_not_exist_is_an_error_with_its_path()
    {
        WriteProject(Json("""{ "name": "common", "path": "proto/common/v1/common.proto" }"""));

        AssertError("project.module_missing", "proto/common/v1/common.proto");
    }

    [Fact]
    public void Unlisted_module_is_reported_and_does_not_stop_loading()
    {
        WriteModule("proto/extra/v1/extra.proto");
        WriteProject(Json(""));

        var result = ProjectLoader.Load(_root);

        Assert.NotNull(result.Project);
        var warning = Assert.Single(result.Warnings);
        Assert.Equal("project.module_unlisted", warning.Code);
        Assert.Equal("proto/extra/v1/extra.proto", warning.Location);
    }

    private void AssertError(string code, string location)
    {
        var result = ProjectLoader.Load(_root);

        Assert.Null(result.Project);
        var error = Assert.Single(result.Errors);
        Assert.Equal(code, error.Code);
        Assert.Equal(location, error.Location);
    }

    private static string Json(string modules) =>
        $$"""{ "formatVersion": 1, "name": "Example", "version": "1.2.3", "modules": [ {{modules}} ] }""";

    private void WriteProject(string json) => File.WriteAllText(Path.Combine(_root, "icd.json"), json);

    private void WriteModule(string path)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "syntax = \"proto3\";\n");
    }
}

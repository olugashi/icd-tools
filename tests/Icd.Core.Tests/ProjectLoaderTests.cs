using Icd.Core.Projects;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-001.</summary>
public sealed class ProjectLoaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("icd-core-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Valid_project_loads_with_all_modules()
    {
        WriteModule("proto/common/v1/common.proto");
        WriteModule("proto/navigation/v1/navigation.proto");
        WriteModule(ProjectLoader.OptionsPath);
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
    public void Byte_order_mark_is_accepted()
    {
        WriteProject("\uFEFF" + Json(""));

        Assert.NotNull(ProjectLoader.Load(_root).Project);
    }

    [Fact]
    public void Missing_project_file_is_an_error()
    {
        AssertError("project.file_missing", "icd.json");
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "name": "B", "version": "1.0.0", "modules": [] }""")]
    public void Invalid_json_is_an_error(string json)
    {
        WriteProject(json);

        AssertError("project.invalid_json", "icd.json");
    }

    [Theory]
    [InlineData("""{ "name": "A", "version": "1.0.0", "modules": [] }""", "project.property_missing", "formatVersion")]
    [InlineData("""{ "formatVersion": 2, "name": "A", "version": "1.0.0", "modules": [], "new": 1 }""", "project.format_unsupported", "formatVersion")]
    [InlineData("""{ "formatVersion": 1, "version": "1.0.0", "modules": [] }""", "project.property_missing", "name")]
    [InlineData("""{ "formatVersion": 1, "name": "", "version": "1.0.0", "modules": [] }""", "project.invalid_value", "name")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "version": "1.0", "modules": [] }""", "project.invalid_value", "version")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "version": "01.0.0", "modules": [] }""", "project.invalid_value", "version")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "version": "1.0.0" }""", "project.property_missing", "modules")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "version": "1.0.0", "modules": {} }""", "project.invalid_value", "modules")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "version": "1.0.0", "modules": [], "extra": 1 }""", "project.property_unknown", "extra")]
    [InlineData("[]", "project.invalid_value", "icd.json")]
    public void Invalid_property_is_named(string json, string code, string location)
    {
        WriteProject(json);

        AssertError(code, location);
    }

    [Theory]
    [InlineData("""{ "path": "proto/a.proto" }""", "project.property_missing", "modules[0].name")]
    [InlineData("""{ "name": "Nav", "path": "proto/a.proto" }""", "project.invalid_value", "modules[0].name")]
    [InlineData("""{ "name": "a", "path": "../a.proto" }""", "project.invalid_value", "modules[0].path")]
    [InlineData("""{ "name": "a", "path": "proto/../../a.proto" }""", "project.invalid_value", "modules[0].path")]
    [InlineData("""{ "name": "a", "path": "/proto/a.proto" }""", "project.invalid_value", "modules[0].path")]
    [InlineData("""{ "name": "a", "path": "proto\\a.proto" }""", "project.invalid_value", "modules[0].path")]
    [InlineData("""{ "name": "a", "path": "proto/icd/v1/options.proto" }""", "project.options_listed", "modules[0].path")]
    [InlineData("""{ "name": "a", "path": "proto/a.proto", "x": 1 }""", "project.property_unknown", "modules[0].x")]
    [InlineData("""{ "name": "a", "path": "proto/a.proto" }, { "name": "a", "path": "proto/b.proto" }""", "project.duplicate", "modules[1].name")]
    [InlineData("""{ "name": "a", "path": "proto/a.proto" }, { "name": "b", "path": "proto/a.proto" }""", "project.duplicate", "modules[1].path")]
    [InlineData("1", "project.invalid_value", "modules[0]")]
    public void Invalid_module_is_named(string modules, string code, string location)
    {
        WriteProject(Json(modules));

        AssertError(code, location);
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

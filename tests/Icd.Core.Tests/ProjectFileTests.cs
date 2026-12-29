using System.Text;
using Icd.Core.Projects;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-001.</summary>
public sealed class ProjectFileTests
{
    [Fact]
    public void Byte_order_mark_is_accepted()
    {
        Assert.NotNull(Read("\uFEFF" + Json("")).Project);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "formatVersion": 1, "name": "A", "name": "B", "version": "1.0.0", "modules": [] }""")]
    public void Invalid_json_is_an_error(string json)
    {
        AssertError(json, "project.invalid_json", "icd.json");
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
        AssertError(json, code, location);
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
        AssertError(Json(modules), code, location);
    }

    [Fact]
    public void Written_project_reads_back_the_same()
    {
        ModuleEntry[] modules = [new("common", "proto/common/v1/common.proto", "System"), new("navigation", "proto/navigation.proto", null)];

        var json = ProjectFile.Write("Ground \"Station\" \u00e9", "1.2.3", modules);
        var project = Read(json).Project!;

        Assert.Equal("Ground \"Station\" \u00e9", project.Name);
        Assert.Equal("1.2.3", project.Version);
        Assert.Equal(modules, project.Modules);
        Assert.Contains("\u00e9", json);
    }

    private static ProjectReadResult Read(string json) => ProjectFile.Read(Encoding.UTF8.GetBytes(json));

    private static void AssertError(string json, string code, string location)
    {
        var result = Read(json);

        Assert.Null(result.Project);
        var error = Assert.Single(result.Errors);
        Assert.Equal(code, error.Code);
        Assert.Equal(location, error.Location);
    }

    private static string Json(string modules) =>
        $$"""{ "formatVersion": 1, "name": "Example", "version": "1.2.3", "modules": [ {{modules}} ] }""";
}

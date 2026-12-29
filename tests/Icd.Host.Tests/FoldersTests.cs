using Icd.Host.Projects;

namespace Icd.Host.Tests;

/// <summary>Requirement ICD-001: the list of projects, and the settings that remember its folder.</summary>
public sealed class FoldersTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("icd-folders-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Projects_are_found_except_in_tool_folders_and_inside_other_projects()
    {
        AddProject("b");
        AddProject("a/deep");
        AddProject("a/deep/inside");
        AddProject("node_modules/x");
        AddProject(".hidden/x");
        AddProject("1/2/3/4/5");

        Assert.Equal(
            [Path.Combine(_root, "a", "deep"), Path.Combine(_root, "b")],
            Folders.FindProjects(_root));
    }

    [Theory]
    [InlineData("relative")]
    [InlineData("")]
    public void Path_that_is_not_complete_is_not_a_folder(string path)
    {
        var issue = Folders.Missing(path, "directory");

        Assert.Equal("folder.not_found", issue!.Code);
        Assert.Equal("directory", issue.Location);
        Assert.Null(Folders.Missing(_root, "directory"));
    }

    [Fact]
    public void Settings_keep_each_choice_and_forget_a_folder_that_is_gone()
    {
        var file = Path.Combine(_root, "new", "settings.json");
        var export = Directory.CreateDirectory(Path.Combine(_root, "export")).FullName;
        new SettingsFile(file).RememberExport("project", export);
        new SettingsFile(file).Root = _root;

        Assert.Equal(_root, new SettingsFile(file).Root);
        Assert.Equal(export, new SettingsFile(file).ExportFolder("project"));
        Directory.Delete(export);
        Assert.Null(new SettingsFile(file).ExportFolder("project"));
    }

    [Fact]
    public void Damaged_settings_count_as_empty()
    {
        var file = Path.Combine(_root, "settings.json");
        File.WriteAllText(file, "{ broken");

        Assert.Null(new SettingsFile(file).Root);
        new SettingsFile(file).Root = _root;
        Assert.Equal(_root, new SettingsFile(file).Root);
    }

    private void AddProject(string path)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_root, path)).FullName;
        File.WriteAllText(Path.Combine(directory, "icd.json"), "{}");
    }
}

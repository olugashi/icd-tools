using System.Text;
using Icd.Core.Projects;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-018.</summary>
public class ProtoImportTests
{
    private static readonly ModuleEntry[] Existing = [new("common", "proto/common/v1/common.proto", null)];

    [Fact]
    public void Files_go_to_the_folder_of_their_package_and_their_imports_follow()
    {
        var plan = ProtoImport.Plan(
            [
                new("CameraStatus.proto", """
                    syntax = "proto3";
                    package cam.v1;
                    import "shared/common.proto";
                    import public "Lens.proto";
                    import "google/protobuf/timestamp.proto";
                    import "lib/icd/v1/options.proto";
                    """),
                new("Lens.proto", "syntax = \"proto3\";\npackage cam.lens.v1;\n"),
                new("options.proto", "syntax = \"proto3\";\npackage icd.v1;\n"),
            ],
            Existing);

        Assert.Empty(plan.Errors);
        Assert.Equal(["camera_status", "lens"], plan.Modules.Select(m => m.Name));
        var content = Encoding.UTF8.GetString(plan.Files["proto/cam/v1/camera_status.proto"]);
        Assert.Contains("import \"common/v1/common.proto\";", content);
        Assert.Contains("import public \"cam/lens/v1/lens.proto\";", content);
        Assert.Contains("import \"google/protobuf/timestamp.proto\";", content);
        Assert.Contains("import \"icd/v1/options.proto\";", content);
    }

    [Theory]
    [InlineData("a.proto", "syntax = \"proto3\";", "import.package_missing")]
    [InlineData("1.proto", "package a.v1;", "import.name_invalid")]
    [InlineData("common.proto", "package other.v1;", "import.name_used")]
    [InlineData("a.proto", "package a.v1;\nimport \"b.proto\";", "import.file_missing")]
    [InlineData("options.proto", "package icd.v1;", "import.nothing")]
    public void File_that_does_not_fit_is_refused_with_the_reason(string name, string content, string code)
    {
        Assert.Equal(code, Assert.Single(ProtoImport.Plan([new(name, content)], Existing).Errors).Code);
    }

    [Fact]
    public void Import_that_fits_two_files_is_not_guessed()
    {
        ModuleEntry[] two = [.. Existing, new("other", "proto/other/v1/common.proto", null)];

        var plan = ProtoImport.Plan([new("a.proto", "package a.v1;\nimport \"common.proto\";")], two);

        Assert.Equal("import.file_ambiguous", Assert.Single(plan.Errors).Code);
    }
}

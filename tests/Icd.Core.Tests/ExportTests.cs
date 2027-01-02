using Icd.Core.Export;
using Icd.Core.Model;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-031.</summary>
public sealed class ExportTests
{
    private static readonly ExportSource Source = new(
        "Town Bakery", "1.2.0",
        [
            Module("common", Message("Dough", Field("core", 1, "double") with { Unit = "degC", Min = -20, Max = 90, Comment = "Frozen is negative." })),
            Module("oven", Message("Report", Field("dough", 1, "common.v1.Dough")) with
            {
                Sent = true,
                Comment = "State of the oven.",
            }),
        ],
        ExportNames.From("Town Bakery")!);

    [Theory]
    [InlineData("Town Bakery", "TownBakery", "town_bakery_icd", "town-bakery-icd")]
    [InlineData("bakery-2 (north)", "Bakery2North", "bakery_2_north_icd", "bakery-2-north-icd")]
    public void Package_names_follow_the_project_name(string project, string csharp, string package, string distribution)
    {
        Assert.Equal(new ExportNames(csharp, package, distribution), ExportNames.From(project));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2 bakeries")]
    [InlineData("\u00e9tude")]
    public void Name_that_cannot_be_a_package_is_refused(string project)
    {
        Assert.Null(ExportNames.From(project));
    }

    [Fact]
    public void Metadata_becomes_a_comment()
    {
        var files = new CSharpExport().Files(Source);

        Assert.Contains(
            "  // Frozen is negative.\n  // Unit: degC\n  // Minimum: -20\n  // Maximum: 90\n  double core = 1;",
            files["proto/common/v1/common.proto"]);
        Assert.Contains("\n// State of the oven.\n// Kind: message\nmessage Report", files["proto/oven/v1/oven.proto"]);
        Assert.DoesNotContain("Kind:", files["proto/common/v1/common.proto"]); // Dough is a structure
        Assert.All(files.Where(f => f.Key.EndsWith(".proto")), f => Assert.StartsWith("// Created by proto-icd from Town Bakery 1.2.0. Do not edit", f.Value));
        Assert.All(files.Values, text => Assert.DoesNotContain("icd/v1/options.proto", text));
    }

    [Fact]
    public void Namespace_of_the_module_is_kept_and_a_missing_one_is_added()
    {
        var own = Source with { Modules = [Source.Modules[0] with { Options = [new FileOption("csharp_namespace", "My.Own")] }] };

        Assert.Contains("\"TownBakery.Common.V1\"", new CSharpExport().Files(Source)["proto/common/v1/common.proto"]);
        Assert.Contains("\"My.Own\"", new CSharpExport().Files(own)["proto/common/v1/common.proto"]);
    }

    [Fact]
    public void Namespace_has_only_the_project_the_module_and_the_version()
    {
        var company = Source with { Modules = [Source.Modules[0] with { Name = "flour_bin", Package = "acme.food.flour_bin.v2" }] };

        Assert.Contains("\"TownBakery.FlourBin.V2\"", new CSharpExport().Files(company)["proto/common/v1/common.proto"]);
    }

    [Fact]
    public void Python_files_import_each_other_inside_the_package()
    {
        Assert.Contains(
            "import \"town_bakery_icd/common/v1/common.proto\";",
            new PythonExport().Files(Source)["proto/town_bakery_icd/oven/v1/oven.proto"]);
    }
}

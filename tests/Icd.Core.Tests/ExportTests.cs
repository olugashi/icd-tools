using Icd.Core.Export;
using Icd.Core.Model;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-031.</summary>
public sealed class ExportTests
{
    private static readonly ExportSource Source = new(
        "Ground Station", "1.2.0",
        [
            Module("common", Message("Position", Field("latitude", 1, "double") with { Unit = "deg", Min = -90, Max = 90, Comment = "North is positive." })),
            Module("navigation", Message("Report", Field("position", 1, "common.v1.Position")) with
            {
                Info = new MessageInfo { Source = "gps", RoutingKey = "nav.report" },
            }),
        ],
        ExportNames.From("Ground Station")!);

    [Theory]
    [InlineData("Ground Station", "GroundStation", "ground_station_icd", "ground-station-icd")]
    [InlineData("radar-2 (north)", "Radar2North", "radar_2_north_icd", "radar-2-north-icd")]
    public void Package_names_follow_the_project_name(string project, string csharp, string package, string distribution)
    {
        Assert.Equal(new ExportNames(csharp, package, distribution), ExportNames.From(project));
    }

    [Theory]
    [InlineData("")]
    [InlineData("2 radars")]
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
            "  // North is positive.\n  // Unit: deg\n  // Minimum: -90\n  // Maximum: 90\n  double latitude = 1;",
            files["proto/common/v1/common.proto"]);
        Assert.Contains("// Sent by: gps\n// Routing key: nav.report\nmessage Report", files["proto/navigation/v1/navigation.proto"]);
        Assert.All(files.Where(f => f.Key.EndsWith(".proto")), f => Assert.StartsWith("// Created by proto-icd from Ground Station 1.2.0. Do not edit", f.Value));
        Assert.All(files.Values, text => Assert.DoesNotContain("icd/v1/options.proto", text));
    }

    [Fact]
    public void Namespace_of_the_module_is_kept_and_a_missing_one_is_added()
    {
        var own = Source with { Modules = [Source.Modules[0] with { Options = [new FileOption("csharp_namespace", "My.Own")] }] };

        Assert.Contains("\"GroundStation.Common.V1\"", new CSharpExport().Files(Source)["proto/common/v1/common.proto"]);
        Assert.Contains("\"My.Own\"", new CSharpExport().Files(own)["proto/common/v1/common.proto"]);
    }

    [Fact]
    public void Namespace_has_only_the_project_the_module_and_the_version()
    {
        var company = Source with { Modules = [Source.Modules[0] with { Name = "fuel_tank", Package = "acme.ground.fuel_tank.v2" }] };

        Assert.Contains("\"GroundStation.FuelTank.V2\"", new CSharpExport().Files(company)["proto/common/v1/common.proto"]);
    }

    [Fact]
    public void Python_files_import_each_other_inside_the_package()
    {
        Assert.Contains(
            "import \"ground_station_icd/common/v1/common.proto\";",
            new PythonExport().Files(Source)["proto/ground_station_icd/navigation/v1/navigation.proto"]);
    }
}

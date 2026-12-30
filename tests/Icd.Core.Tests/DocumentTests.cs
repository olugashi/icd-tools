using System.IO.Compression;
using System.Xml.Linq;
using Icd.Core.Documents;
using Icd.Core.Model;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-040.</summary>
public sealed class DocumentTests
{
    private static readonly MessageInfo Sent = new() { Source = "gps", Target = "display" };

    private static readonly IcdModule Common = Module(
        "common",
        Message("Position", Field("latitude", 1, "double") with { Unit = "deg", Min = -90, Comment = "North <is> positive." }),
        Message("Node", Field("children", 1, "common.v1.Node") with { Cardinality = Cardinality.List }));

    private static readonly IcdModule Station = Module(
        "fuel_tank",
        Message(
            "Report",
            Field("position", 1, "common.v1.Position") with { Cardinality = Cardinality.List },
            Field("mode", 2, "fuel_tank.v1.Mode"),
            Field("tree", 3, "common.v1.Node"),
            Field("names", 4, "string") with { Cardinality = Cardinality.Map, KeyType = "int32" }) with { Info = Sent })
        with { Enums = [Enum("Mode", ("MODE_NA", 0), ("MODE_ON", 1))] };

    private static IReadOnlyList<IcdDocument> Create(params IcdModule[] modules) =>
        DocumentSet.Create("Ground", "1.2.0", modules, new DateOnly(2026, 12, 30));

    [Fact]
    public void Each_module_with_messages_gets_a_document_and_one_has_all()
    {
        var other = Module("nav", Message("Fix") with { Info = Sent });

        var documents = Create(Common, Station, other);

        Assert.Equal(["ICD-1.2.0-fuel_tank", "ICD-1.2.0-nav", "ICD-1.2.0-merged"], documents.Select(d => d.FileName));
        Assert.Equal("Ground ICD 1.2.0 - Fuel Tank", documents[0].Heading);
        Assert.Equal(["Fuel Tank", "Nav"], documents[2].Modules.Select(m => m.Title));
        Assert.Equal("Source: Ground 1.2.0. Generated 2026-12-30. Messages: 2.", documents[2].Source);
        Assert.Empty(Create(Common));
    }

    [Fact]
    public void Module_with_the_name_merged_keeps_its_own_document()
    {
        var documents = Create(Module("merged", Message("Fix") with { Info = Sent }));

        Assert.Equal(["ICD-1.2.0-merged", "ICD-1.2.0-all-modules"], documents.Select(d => d.FileName));
    }

    [Fact]
    public void Fields_contain_the_content_of_their_type()
    {
        var fields = Create(Common, Station)[0].Modules[0].Messages[0].Fields;

        Assert.Equal(("struct", "Position", "LIST"), (fields[0].Kind, fields[0].TypeName, fields[0].Marks[0]));
        Assert.Equal(["North <is> positive.", "Unit: deg", "Minimum: -90"], Assert.Single(fields[0].Children).Lines);
        Assert.Equal(["MODE_NA = 0", "MODE_ON = 1"], fields[1].EnumValues);
        Assert.Equal(("map", "int32 to string"), (fields[3].Kind, fields[3].TypeName));
    }

    [Fact]
    public void Structure_that_contains_itself_ends()
    {
        var child = Assert.Single(Create(Common, Station)[0].Modules[0].Messages[0].Fields[2].Children);

        Assert.Empty(child.Children);
        Assert.Contains("Contains Node again", Assert.Single(child.Lines));
    }

    [Fact]
    public void Html_is_escaped_and_needs_no_other_file()
    {
        var html = HtmlDocument.Write(Create(Common, Station)[0]);

        Assert.Contains("North &lt;is&gt; positive.", html);
        Assert.Contains("href=\"ICD-1.2.0-merged.html\"", html);
        Assert.Contains("Sender: gps", html);
        Assert.DoesNotContain("http", html);
        Assert.DoesNotContain(" src=", html);
    }

    [Fact]
    public void Word_file_is_valid_xml_and_always_the_same()
    {
        var hostile = Station with { Messages = [Station.Messages[0] with { Comment = "\u05e9\u05dc\u05d5\u05dd <b> & \u0001\nsecond" }] };
        var document = Create(Common, hostile)[0];

        var bytes = WordDocument.Write(document);

        Assert.Equal(bytes, WordDocument.Write(document));
        using var archive = new ZipArchive(new MemoryStream(bytes));
        var parts = archive.Entries.ToDictionary(e => e.FullName, e => XDocument.Load(e.Open()));
        Assert.Equal(6, parts.Count);
        var text = parts["word/document.xml"].ToString();
        Assert.Contains("<w:bidi", text);
        Assert.Contains("&lt;b&gt; &amp; ", text);
        Assert.Contains("MODE_ON = 1", text);
    }
}

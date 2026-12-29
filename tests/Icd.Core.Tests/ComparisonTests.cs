using Icd.Core.Model;
using Icd.Core.Rules;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirements ICD-021 and ICD-022.</summary>
public sealed class ComparisonTests
{
    private static readonly IcdMessage Old = Message("M", Field("a", 1), Field("b", 2)) with
    {
        Info = new MessageInfo { Exchange = "x", RoutingKey = "r" },
    };

    public static IEnumerable<object[]> Changes() =>
    [
        [Old with { Fields = [Field("a", 1)] }, "field.removed", Impact.Breaking],
        [Old with { Fields = [Field("a", 1), Field("c", 2)] }, "field.renamed", Impact.Breaking],
        [Old with { Fields = [Field("a", 1), Field("b", 2, "string")] }, "field.type", Impact.Breaking],
        [Old with { Fields = [Field("a", 1), Field("b", 2) with { Cardinality = Cardinality.List }] }, "field.type", Impact.Breaking],
        [Old with { Fields = [Field("a", 1), Field("b", 2) with { Group = "g" }] }, "field.group", Impact.Breaking],
        [Old with { Info = new MessageInfo { Exchange = "x", RoutingKey = "other" } }, "message.routing_key", Impact.Breaking],
        [Old with { Info = null }, "message.now_structure", Impact.Breaking],
        [Old with { Fields = [Field("a", 1), Field("b", 2), Field("c", 3)] }, "field.added", Impact.Addition],
        [Old with { Messages = [Message("N")] }, "message.added", Impact.Addition],
        [Old with { Fields = [Field("b", 2), Field("a", 1)] }, "message.reordered", Impact.Documentation],
        [Old with { Fields = [Field("a", 1), Field("b", 2) with { Unit = "m" }] }, "field.unit", Impact.Documentation],
        [Old with { Comment = "Text" }, "message.comment", Impact.Documentation],
    ];

    [Theory]
    [MemberData(nameof(Changes))]
    public void Each_change_has_the_documented_impact(IcdMessage current, string code, Impact impact)
    {
        var change = Assert.Single(Comparison.Compare([Module("a", Old)], [Module("a", current)]));

        Assert.Equal(code, change.Code);
        Assert.Equal(impact, change.Impact);
    }

    [Fact]
    public void Structure_that_becomes_a_sent_message_is_an_addition()
    {
        var change = Assert.Single(Comparison.Compare([Module("a", Old with { Info = null })], [Module("a", Old)]));

        Assert.Equal("message.now_sent", change.Code);
        Assert.Equal(Impact.Addition, change.Impact);
    }

    [Fact]
    public void Same_model_has_no_changes()
    {
        Assert.Empty(Comparison.Compare([Module("a", Old)], [Module("a", Old)]));
    }

    [Fact]
    public void Removed_module_is_breaking()
    {
        Assert.Equal(Impact.Breaking, Assert.Single(Comparison.Compare([Module("a"), Module("b")], [Module("a")])).Impact);
    }

    [Theory]
    [InlineData(Impact.Documentation, "1.3.1")]
    [InlineData(Impact.Addition, "1.4.0")]
    [InlineData(Impact.Breaking, "2.0.0")]
    public void Suggested_version_follows_the_largest_change(Impact impact, string expected)
    {
        Change[] changes = [new("x", Impact.Documentation, "", ""), new("y", impact, "", "")];

        Assert.Equal(expected, new IcdVersion(1, 3, 0).Next(changes).ToString());
    }

    [Theory]
    [InlineData("1.4.0", "version.major_required")]
    [InlineData("1.3.0", "version.not_newer")]
    [InlineData("2.0.0", null)]
    public void Breaking_change_needs_a_new_major_version(string next, string? code)
    {
        Change[] changes = [new("x", Impact.Breaking, "", "")];

        Assert.Equal(code, new IcdVersion(1, 3, 0).CheckNext(IcdVersion.TryParse(next)!, changes)?.Code);
    }
}

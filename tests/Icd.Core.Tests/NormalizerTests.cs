using Icd.Core.Model;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirement ICD-020.</summary>
public sealed class NormalizerTests
{
    [Fact]
    public void New_fields_get_the_next_numbers()
    {
        var result = Normalize(Message("M", Field("a"), Field("b", 4), Field("c")));

        Assert.Equal([5, 4, 6], result.Fields.Select(f => f.Number!.Value));
    }

    [Fact]
    public void Numbers_reserved_by_protocol_buffers_are_skipped()
    {
        Assert.Equal(20000, Normalize(Message("M", Field("a", 18999), Field("b"))).Fields[1].Number);
    }

    [Fact]
    public void Reordering_never_changes_a_number()
    {
        var published = Message("M", Field("a", 1), Field("b", 2));

        var result = Normalize(Message("M", Field("b", 2), Field("a", 1)), published);

        Assert.Equal(["b2", "a1"], result.Fields.Select(f => $"{f.Name}{f.Number}"));
        Assert.Empty(result.Reserved.Numbers);
    }

    [Fact]
    public void Deleting_a_published_field_retires_its_number_and_name()
    {
        var published = Message("M", Field("a", 1), Field("b", 2), Field("c", 3));

        var result = Normalize(Message("M", Field("a", 1), Field("new")), published);

        Assert.Equal([new NumberRange(2, 3)], result.Reserved.Numbers);
        Assert.Equal(["b", "c"], result.Reserved.Names);
        Assert.Equal(4, result.Fields[1].Number);
    }

    [Fact]
    public void Deleting_an_unpublished_field_retires_nothing()
    {
        Assert.Empty(Normalize(Message("M", Field("a", 1))).Reserved.Numbers);
    }

    [Fact]
    public void A_published_reservation_cannot_be_removed()
    {
        var published = Message("M", Field("a", 1)) with { Reserved = new Reserved { Numbers = [new NumberRange(7, 9)], Names = ["old"] } };

        var result = Normalize(Message("M", Field("a", 1)), published);

        Assert.Equal([new NumberRange(7, 9)], result.Reserved.Numbers);
        Assert.Equal(["old"], result.Reserved.Names);
    }

    [Fact]
    public void Fields_of_a_group_are_kept_together()
    {
        var result = Normalize(Message("M", Field("a", 1) with { Group = "g" }, Field("b", 2), Field("c", 3) with { Group = "g" }));

        Assert.Equal(["a", "c", "b"], result.Fields.Select(f => f.Name));
        Assert.Equal("g", Assert.Single(result.Groups).Name);
    }

    /// <summary>The UI has the same rule to rename the value, and <c>model.test.ts</c> has the same names.</summary>
    [Theory]
    [InlineData("BakeMode", "BAKE_MODE_UNSPECIFIED")]
    [InlineData("Link", "LINK_UNSPECIFIED")]
    [InlineData("LEDMode", "LED_MODE_UNSPECIFIED")]
    [InlineData("ABc", "A_BC_UNSPECIFIED")]
    [InlineData("Mode2D", "MODE2_D_UNSPECIFIED")]
    [InlineData("Bake_Mode", "BAKE_MODE_UNSPECIFIED")]
    [InlineData("HTTPServerState", "HTTP_SERVER_STATE_UNSPECIFIED")]
    public void Empty_enum_gets_a_zero_value(string name, string expected)
    {
        var module = Module("a") with { Enums = [Enum(name)] };

        var value = Assert.Single(Rules.Normalizer.Normalize(Draft(module), null).Modules[0].Enums[0].Values);

        Assert.Equal(expected, value.Name);
        Assert.Equal(0, value.Number);
    }

    [Fact]
    public void Deleting_a_published_enum_value_retires_it()
    {
        var published = Module("a") with { Enums = [Enum("E", ("E_UNSPECIFIED", 0), ("E_A", 1))] };
        var current = Module("a") with { Enums = [Enum("E", ("E_UNSPECIFIED", 0), ("E_B", null))] };

        var result = Rules.Normalizer.Normalize(Draft(current), [published]).Modules[0].Enums[0];

        Assert.Equal([new NumberRange(1, 1)], result.Reserved.Numbers);
        Assert.Equal(["E_A"], result.Reserved.Names);
        Assert.Equal(2, result.Values[1].Number);
    }
}

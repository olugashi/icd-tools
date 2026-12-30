using Icd.Core.Model;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirements ICD-011 and ICD-020.</summary>
public sealed class ValidatorTests
{
    [Fact]
    public void Valid_model_has_no_issues()
    {
        var module = Module("a", Message("M", Field("x", 1), Field("mode", 2, "a.v1.Mode"))) with
        {
            Enums = [Enum("Mode", ("MODE_UNSPECIFIED", 0), ("MODE_ON", 1))],
        };

        var result = Validate(module);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
    }

    public static IEnumerable<object?[]> Sending() =>
    [
        [null, 0],
        [new MessageInfo(), 1],
        [new MessageInfo { Source = "s", Target = "t" }, 1],
        [new MessageInfo { Source = "s", Target = "t", Exchange = "x" }, 0],
        [new MessageInfo { Source = "s", Target = "t", RoutingKey = "r" }, 0],
    ];

    [Theory]
    [MemberData(nameof(Sending))]
    public void Sent_message_needs_a_sender_a_receiver_and_an_address(MessageInfo? info, int warnings)
    {
        var result = Validate(Module("a", Message("M", Field("x", 1)) with { Info = info }));

        Assert.Empty(result.Errors);
        Assert.Equal(warnings, result.Warnings.Count(w => w.Code == "message.details_missing"));
    }

    public static IEnumerable<object[]> InvalidFields() =>
    [
        [Field("", 1), "name.required", "name"],
        [Field("two words", 1), "name.invalid", "name"],
        [Field("x", 0), "number.not_allowed", "number"],
        [Field("x", 19500), "number.not_allowed", "number"],
        [Field("x", 536870912), "number.not_allowed", "number"],
        [Field("x", 1, ""), "type.required", "type"],
        [Field("x", 1, "a.v1.Missing"), "type.unknown", "type"],
        [Field("x", 1) with { Cardinality = Cardinality.Map, KeyType = "double" }, "type.key_invalid", "keyType"],
        [Field("x", 1) with { Min = 2, Max = 1 }, "range.reversed", "max"],
    ];

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public void Invalid_field_is_reported_at_its_cell(IcdField field, string code, string cell)
    {
        var error = Assert.Single(Validate(Module("a", Message("M", field))).Errors);

        Assert.Equal(code, error.Code);
        Assert.Equal($"modules/0/messages/0/fields/0/{cell}", error.Location);
    }

    [Theory]
    [InlineData("old", 1, "name.retired")]
    [InlineData("x", 7, "number.retired")]
    public void Retired_number_or_name_cannot_be_used_again(string name, int number, string code)
    {
        var message = Message("M", Field(name, number)) with { Reserved = new Reserved { Numbers = [new NumberRange(7, 7)], Names = ["old"] } };

        Assert.Equal(code, Assert.Single(Validate(Module("a", message)).Errors).Code);
    }

    [Theory]
    [InlineData("x", 2, "name.duplicate")]
    [InlineData("y", 1, "number.duplicate")]
    [InlineData("_x", 2, "")]
    [InlineData("a_b", 2, "name.too_similar")]
    public void Conflicting_fields_are_reported(string name, int number, string code)
    {
        var errors = Validate(Module("a", Message("M", Field("x", 1), Field("aB", 9), Field(name, number)))).Errors;

        Assert.Equal(code, errors.Count == 0 ? "" : Assert.Single(errors).Code);
    }

    [Fact]
    public void Enum_values_share_the_scope_around_the_enum()
    {
        var module = Module("a") with { Enums = [Enum("A", ("NONE", 0)), Enum("B", ("NONE", 0))] };

        Assert.Equal("modules/0/enums/1/values/0/name", Assert.Single(Validate(module).Errors).Location);
    }

    [Fact]
    public void First_enum_value_must_be_zero()
    {
        var module = Module("a") with { Enums = [Enum("A", ("A_X", 1))] };

        Assert.Equal("enum.first_not_zero", Assert.Single(Validate(module).Errors).Code);
    }

    [Fact]
    public void Modules_that_use_each_other_are_reported()
    {
        var errors = Validate(
            Module("a", Message("A", Field("x", 1, "b.v1.B"))),
            Module("b", Message("B", Field("x", 1, "a.v1.A")))).Errors;

        Assert.Equal(["module.cycle", "module.cycle"], errors.Select(e => e.Code));
    }

    [Theory]
    [InlineData("google.protobuf")]
    [InlineData("icd.v1")]
    [InlineData("Bad Package")]
    public void Invalid_package_is_reported(string package)
    {
        Assert.Equal("module.package_invalid", Assert.Single(Validate(Module("a") with { Package = package }).Errors).Code);
    }

    [Theory]
    [InlineData("MODE_UNSPECIFIED", false)]
    [InlineData("NONE", false)]
    [InlineData("None", false)]
    [InlineData("MODE_NA", false)]
    [InlineData("MODE_UNKNOWN", false)]
    [InlineData("MODE_ON", true)]
    [InlineData("MODE_ARENA", true)]
    public void Zero_value_with_a_meaning_gives_a_recommendation(string name, bool expected)
    {
        var result = Validate(Module("a") with { Enums = [Enum("Mode", (name, 0), ("MODE_OTHER", 1))] });

        Assert.Equal(expected, result.Warnings.Any(w => w.Code == "enum.zero_has_meaning"));
    }
}

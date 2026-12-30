using Icd.Core.Rules;
using static Icd.Core.Tests.Sample;

namespace Icd.Core.Tests;

/// <summary>Requirements ICD-011, ICD-020 and ICD-021.</summary>
public sealed class DraftCheckTests
{
    [Fact]
    public void Draft_is_completed_and_shown_as_a_file()
    {
        var check = DraftCheck.Run(Draft(Module("a", Message("M", Field("x")))), null, "1.0.0");

        Assert.Equal(1, check.Draft.Modules[0].Messages[0].Fields[0].Number);
        Assert.Contains("int32 x = 1;", check.Previews["proto/a/v1/a.proto"]);
        Assert.Empty(check.Changes);
    }

    [Theory]
    [InlineData("x", "1.0.0")]
    [InlineData("y", "2.0.0")]
    public void Version_is_suggested_only_for_a_change(string name, string version)
    {
        var published = Module("a", Message("M", Field("x", 1)));

        Assert.Equal(version, DraftCheck.Run(Draft(Module("a", Message("M", Field(name, 1)))), [published], "1.0.0").SuggestedVersion);
    }

    [Fact]
    public void Project_that_was_never_published_keeps_its_version()
    {
        Assert.Equal("1.0.0", DraftCheck.Run(Draft(Module("a")), null, "1.0.0").SuggestedVersion);
    }

    [Fact]
    public void Two_modules_with_the_same_file_are_reported_and_do_not_stop_the_check()
    {
        var check = DraftCheck.Run(Draft(Module("a"), Module("a")), null, "1.0.0");

        Assert.Contains(check.Errors, e => e.Code == "name.duplicate" && e.Location == "modules/1/path");
        Assert.Single(check.Previews);
    }
}

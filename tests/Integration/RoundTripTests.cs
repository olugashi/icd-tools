using Icd.Core.Model;
using Icd.Core.Proto;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-003 and ICD-004.</summary>
public sealed class RoundTripTests
{
    private const string Everything = """
        // Copyright line one.
        // Line two.

        // Second header block.

        syntax = "proto3";

        // About the package.
        package a.v1; // Trailing text.

        import "google/protobuf/timestamp.proto";
        import "icd/v1/options.proto";

        option csharp_namespace = "Example.A";
        option java_multiple_files = true;

        /* Block comment
         * with two lines.
         */
        message Everything {
          option deprecated = true;
          option (icd.v1.message) = {};
          reserved 100 to 110, 50, 536870000 to max;
          reserved "old", "older";

          // Leading.
          //
          //   Indented.
          double a = 1 [(icd.v1.field).unit = "°C", (icd.v1.field).min = -1e300, (icd.v1.field).max = 0.30000000000000004]; // Trailing.
          optional int32 b = 2 [(icd.v1.field).unit = "one \"quoted\" \\ name"];
          repeated sint64 c = 3 [deprecated = true];
          map<string, Nested> d = 4;
          // About the choice.
          oneof choice {
            // First.
            string e = 5;
            Nested.Deep f = 6;
          }
          google.protobuf.Timestamp g = 7;
          Mode h = 8;
          Everything self = 9;
          bytes i = 20;

          message Nested {
            message Deep {
              Mode mode = 1;
              enum Mode { MODE_NONE = 0; }
            }
            Deep deep = 1;
          }
          enum Inner {
            option deprecated = true;
            INNER_UNSPECIFIED = 0;
            // Negative.
            INNER_LOW = -5 [deprecated = true];
            reserved 7, 9 to max;
            reserved "INNER_OLD";
          }
        }

        enum Mode {
          MODE_UNSPECIFIED = 0;
          MODE_ON = 1; // On.
        }
        """;

    [Fact]
    public async Task Every_supported_construct_survives_a_round_trip()
    {
        using var project = TestProject.WithModule(Everything);
        var first = await project.LoadAsync();
        var message = first.Draft.Modules[0].Messages[0];

        // Force a rewrite, then undo the change.
        var changed = await project.SaveAsync(first, TestProject.Edit(first.Draft, m => m with { Comment = "Other" }));
        var second = await project.SaveAsync(changed, first.Draft);

        Assert.Empty(first.Warnings);
        Assert.True(ModelComparer.SameContent(first.Draft, second.Draft));
        Assert.Equal("Copyright line one.\nLine two.\n\nSecond header block.", first.Draft.Modules[0].Header);
        Assert.Equal("About the package.\nTrailing text.", first.Draft.Modules[0].Comment);
        Assert.Equal("Block comment\nwith two lines.", message.Comment);
        Assert.Equal("Leading.\n\n  Indented.\nTrailing.", message.Fields[0].Comment);
        Assert.Equal(-1e300, message.Fields[0].Min);
        Assert.Equal("one \"quoted\" \\ name", message.Fields[1].Unit);
        Assert.Equal("About the choice.", Assert.Single(message.Groups).Comment);
        Assert.Equal("a.v1.Everything.Nested.Deep", message.Fields[5].Type);
        Assert.Equal(new NumberRange(9, int.MaxValue), message.Enums[0].Reserved.Numbers[1]);
    }

    [Fact]
    public async Task Sent_messages_and_structures_stay_different()
    {
        using var project = TestProject.WithModule("""
            syntax = "proto3";
            package a.v1;
            import "icd/v1/options.proto";
            message Sent { option (icd.v1.message) = {}; Part part = 1; }
            message Part { int32 x = 1; }
            """);
        var loaded = await project.LoadAsync();
        var saved = await project.SaveAsync(loaded, TestProject.Edit(loaded.Draft, m => m with { Comment = "Changed" }));

        Assert.True(saved.Draft.Modules[0].Messages[0].Sent);
        Assert.False(saved.Draft.Modules[0].Messages[1].Sent);
        Assert.Contains("option (icd.v1.message) = {};", project.Read(saved.Draft.Modules[0].Path));
    }

    /// <summary>Earlier versions stored the sender, the receiver, the rate and the broker address in the ICD.</summary>
    [Fact]
    public async Task System_details_of_an_earlier_version_are_reported_and_removed_with_the_next_save()
    {
        using var project = TestProject.WithModule("""
            syntax = "proto3";
            package a.v1;
            import "icd/v1/options.proto";
            message Sent {
              option (icd.v1.message) = { source: "s" target: "t" rate_hz: 2 transport: { exchange: "x" routing_key: "r" } };
              int32 x = 1;
            }
            message Other {
              option (icd.v1.message) = { target: "t" };
            }
            """);

        var loaded = await project.LoadAsync();
        var path = loaded.Draft.Modules[0].Path;
        Assert.Equal(("proto.system_details_removed", path), Assert.Single(loaded.Warnings) is var w ? (w.Code, w.Location) : default);
        Assert.True(loaded.Draft.Modules[0].Messages[0].Sent);

        var saved = await project.SaveAsync(loaded, loaded.Draft);

        Assert.Empty(saved.Warnings);
        Assert.Equal(2, project.Read(path).Split("option (icd.v1.message) = {};").Length - 1);
        Assert.True(ModelComparer.SameContent(loaded.Draft, saved.Draft));
    }

    [Fact]
    public async Task Example_is_already_in_the_format_of_the_writer()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var types = new TypeIndex(loaded.Draft.Modules);

        foreach (var module in loaded.Draft.Modules)
        {
            Assert.Equal(project.Read(module.Path), ProtoWriter.Write(module, types));
        }

        Assert.Equal(project.Read("proto/icd/v1/options.proto"), OptionsProto.Content);
        Assert.Empty(await project.Store.CompareWithPublishedAsync(loaded, default));
    }

    [Fact]
    public async Task Saving_without_a_change_writes_nothing()
    {
        using var project = TestProject.WithModule(Everything);
        project.Write("proto/icd/v1/options.proto", OptionsProto.Content);
        var before = project.Snapshot();
        var loaded = await project.LoadAsync();

        await project.SaveAsync(loaded, loaded.Draft);

        Assert.Equal(before.Values, project.Snapshot().Values);
    }

    [Fact]
    public async Task Only_the_changed_module_is_written()
    {
        using var project = TestProject.FromExample();
        project.Write("proto/common/v1/common.proto", project.Read("proto/common/v1/common.proto").Replace("message", "\n\n\nmessage"));
        var common = project.Read("proto/common/v1/common.proto");
        var loaded = await project.LoadAsync();

        await project.SaveAsync(loaded, TestProject.Edit(loaded.Draft, m => m with { Comment = "New" }, "oven"));

        Assert.Equal(common, project.Read("proto/common/v1/common.proto"));
        Assert.Contains("// New\n", project.Read("proto/oven/v1/oven.proto"));
    }

    [Theory]
    [InlineData("syntax = \"proto3\"; package a.v1; message M {} service S { rpc R(M) returns (M); }", "service")]
    [InlineData("syntax = \"proto3\"; package a.v1; import public \"google/protobuf/any.proto\"; message M { google.protobuf.Any a = 1; }", "import public")]
    [InlineData("syntax = \"proto3\"; package a.v1; message M { int32 a = 1 [json_name = \"other\"]; }", "json_name")]
    [InlineData("syntax = \"proto3\"; package a.v1; message M { repeated int32 a = 1 [packed = false]; }", "option or feature 2")]
    [InlineData("syntax = \"proto3\"; package a.v1; enum E { option allow_alias = true; A = 0; B = 0; }", "option or feature 2")]
    [InlineData("syntax = \"proto2\"; package a.v1; message M { optional int32 a = 1; }", "syntax")]
    [InlineData("edition = \"2023\"; package a.v1; message M { int32 a = 1; }", "syntax")]
    public async Task Unsupported_construct_is_an_error(string proto, string construct)
    {
        using var project = TestProject.WithModule(proto);

        var result = await project.Store.LoadAsync(project.Root, default);

        Assert.Null(result.Value);
        Assert.Contains(result.Errors, e => e.Code == "proto.unsupported" && e.Parameters[0] == construct
            && e.Location.StartsWith("proto/a/v1/a.proto", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Syntax_error_has_a_file_and_line()
    {
        using var project = TestProject.WithModule("syntax = \"proto3\";\npackage a.v1;\nmessage M { int32 = 1; }\n");

        var result = await project.Store.LoadAsync(project.Root, default);

        Assert.Equal("proto/a/v1/a.proto:3", result.Errors[0].Location);
    }

    [Fact]
    public async Task Comment_that_cannot_be_kept_is_reported()
    {
        using var project = TestProject.WithModule("""
            syntax = "proto3";
            package a.v1;

            // Section title.

            message M {}
            """);

        Assert.Equal("proto.comment_lost", Assert.Single((await project.LoadAsync()).Warnings).Code);
    }

    [Fact]
    public async Task Names_that_hide_each_other_still_refer_to_the_right_type()
    {
        using var project = TestProject.WithModule("""
            syntax = "proto3";
            package a.v1;

            message Point { int32 x = 1; }

            message Outer {
              Point inner = 1;
              .a.v1.Point outer = 2;
              message Point { int32 y = 1; }
            }
            """);
        var loaded = await project.LoadAsync();

        var saved = await project.SaveAsync(loaded, TestProject.Edit(loaded.Draft, m => m with { Comment = "Changed" }));

        Assert.Equal(["a.v1.Outer.Point", "a.v1.Point"], saved.Draft.Modules[0].Messages[1].Fields.Select(f => f.Type));
    }
}

using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Rules;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-004, ICD-020 and ICD-022.</summary>
public sealed class SaveTests
{
    private const string Module = "proto/oven/v1/oven.proto";

    [Fact]
    public async Task Deleting_a_published_field_retires_it_and_needs_a_major_version()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();

        var saved = await project.SaveAsync(loaded, DeleteTemperature(loaded.Draft));
        var tooSmall = await project.Store.PublishAsync(project.Root, "1.1.0", saved.Revision, default);
        var published = await project.Store.PublishAsync(project.Root, "2.0.0", saved.Revision, default);

        Assert.Contains("  reserved 2;\n  reserved \"temperature\";\n", project.Read(Module));
        Assert.Equal("version.major_required", Assert.Single(tooSmall.Errors).Code);
        Assert.Equal("2.0.0", published.Value!.Version);
        Assert.Empty(await project.Store.CompareWithPublishedAsync(published.Value, default));
    }

    [Fact]
    public async Task Publishing_without_a_change_is_refused()
    {
        using var project = TestProject.FromExample();

        var result = await project.Store.PublishAsync(project.Root, "1.0.1", (await project.LoadAsync()).Revision, default);

        Assert.Equal("publish.no_changes", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task Publishing_a_project_without_modules_is_refused()
    {
        using var project = new TestProject();
        var created = await project.Store.CreateAsync(Path.Combine(project.Root, "empty"), "Empty", default);

        var result = await project.Store.PublishAsync(created.Value!.Directory, "1.0.0", created.Value.Revision, default);
        var opened = await project.Store.LoadAsync(created.Value.Directory, default);

        Assert.Equal("publish.no_modules", Assert.Single(result.Errors).Code);
        Assert.False(File.Exists(Path.Combine(created.Value.Directory, "baseline.binpb")));
        Assert.Empty(opened.Errors);
    }

    [Fact]
    public async Task First_publish_creates_the_baseline()
    {
        using var project = TestProject.FromExample();
        File.Delete(Path.Combine(project.Root, "baseline.binpb"));
        var loaded = await project.LoadAsync();

        var result = await project.Store.PublishAsync(project.Root, "1.0.0", loaded.Revision, default);

        Assert.Null(loaded.Published);
        Assert.NotNull(result.Value!.Published);
    }

    [Fact]
    public async Task Invalid_draft_leaves_all_files_unchanged()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var before = project.Snapshot();

        var result = await project.Store.SaveAsync(
            project.Root, TestProject.Edit(loaded.Draft, m => m with { Name = "not valid" }, "oven"), loaded.Revision, default);

        Assert.Null(result.Value);
        Assert.Equal(before.Values, project.Snapshot().Values);
    }

    [Fact]
    public async Task Change_on_disk_is_a_conflict_and_is_kept()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        project.Write(Module, project.Read(Module).Replace("Temperature of the air.", "Changed by someone else."));
        var before = project.Snapshot();

        var result = await project.Store.SaveAsync(project.Root, DeleteTemperature(loaded.Draft), loaded.Revision, default);

        Assert.Equal(FailureKind.Conflict, result.Kind);
        Assert.Equal(before.Values, project.Snapshot().Values);
    }

    [Fact]
    public async Task Missing_buf_is_reported()
    {
        using var project = TestProject.FromExample();

        var result = await new ProjectStore(new BufTool("no-such-buf")).LoadAsync(project.Root, default);

        Assert.Equal("tool.buf_missing", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task Content_that_the_compiler_loses_is_never_saved()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var before = project.Snapshot();
        var compiler = new CompilerDouble();
        var store = new ProjectStore(compiler);

        // The second answer is the same as the first, so it does not contain the change of the user.
        CompileResult? first = null;
        compiler.AfterCompile = (_, result) => first ??= result;
        var saved = await store.SaveAsync(project.Root, DeleteTemperature(loaded.Draft), loaded.Revision, default);

        Assert.Equal("save.verification_failed", Assert.Single(saved.Errors).Code);
        Assert.Equal(before.Values, project.Snapshot().Values);
    }

    [Fact]
    public async Task Change_on_disk_during_the_checks_is_a_conflict()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var compiler = new CompilerDouble();
        compiler.AfterCompile = (count, result) =>
        {
            if (count == 2)
            {
                project.Write(Module, "// Someone else.\n" + project.Read(Module));
            }

            return result;
        };

        var saved = await new ProjectStore(compiler).SaveAsync(project.Root, DeleteTemperature(loaded.Draft), loaded.Revision, default);

        Assert.Equal(FailureKind.Conflict, saved.Kind);
        Assert.StartsWith("// Someone else.", project.Read(Module));
    }

    [Fact]
    public async Task Breaking_change_that_only_the_compiler_finds_needs_a_major_version()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var saved = await project.SaveAsync(loaded, TestProject.Edit(loaded.Draft, m => m with { Comment = "Other" }, "oven"));
        var store = new ProjectStore(new CompilerDouble { Breaking = [new Issue("proto.breaking", Module, "Only buf knows.")] });

        var change = Assert.Single(await store.CompareWithPublishedAsync(saved, default), c => c.Impact == Impact.Breaking);
        var result = await store.PublishAsync(project.Root, "1.0.1", saved.Revision, default);

        Assert.Equal("Only buf knows.", change.After);
        Assert.Equal("version.major_required", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task Module_can_be_added_and_removed()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var added = new IcdModule
        {
            Name = "shop", Path = "proto/shop/v1/shop.proto", Package = "shop.v1", Owner = "Shop team",
            Messages = [new IcdMessage { Name = "Order", Fields = [new IcdField { Name = "dough", Type = "common.v1.Dough" }] }],
        };

        var saved = await project.SaveAsync(loaded, loaded.Draft with { Modules = [.. loaded.Draft.Modules, added] });
        Assert.Contains("import \"common/v1/common.proto\";", project.Read(added.Path));
        await project.SaveAsync(saved, loaded.Draft);

        Assert.False(File.Exists(Path.Combine(project.Root, added.Path)));
        Assert.True(ModelComparer.SameContent(loaded.Draft, (await project.LoadAsync()).Draft));
    }

    [Fact]
    public async Task New_module_does_not_replace_an_unlisted_file()
    {
        using var project = TestProject.FromExample();
        project.Write("proto/extra/v1/extra.proto", "syntax = \"proto3\";\npackage extra.v1;\n");
        var loaded = await project.LoadAsync();
        var module = new IcdModule { Name = "extra", Path = "proto/extra/v1/extra.proto", Package = "extra.v1" };

        var refused = await project.Store.SaveAsync(
            project.Root, loaded.Draft with { Modules = [.. loaded.Draft.Modules, module] }, loaded.Revision, default);
        var included = await project.Store.IncludeAsync(project.Root, module.Path, module.Name, loaded.Revision, default);

        Assert.Equal("project.module_unlisted", Assert.Single(loaded.Warnings).Code);
        Assert.Equal("module.file_exists", Assert.Single(refused.Errors).Code);
        Assert.Equal(3, included.Value!.Draft.Modules.Count);
    }

    [Fact]
    public async Task Files_from_outside_become_modules()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();

        var result = await project.Store.ImportAsync(
            project.Root,
            [new("Mixer.proto", """
                syntax = "proto3";
                package mixer.v1;
                import "common.proto";
                message Mix { common.v1.Dough dough = 1; }
                """)],
            loaded.Revision, default);

        Assert.Empty(result.Errors);
        var mixer = result.Value!.Draft.Modules[^1];
        Assert.Equal(("mixer", "proto/mixer/v1/mixer.proto"), (mixer.Name, mixer.Path));
        Assert.Equal("common.v1.Dough", mixer.Messages[0].Fields[0].Type);
        // The module can be saved like any other.
        await project.SaveAsync(result.Value, TestProject.Edit(result.Value.Draft, m => m with { Comment = "Seen" }, "mixer"));
    }

    [Theory]
    [InlineData("syntax = \"proto3\";\npackage bad.v1;\nmessage A { Missing b = 1; }", "proto.compile_error")]
    [InlineData("syntax = \"proto2\";\npackage bad.v1;\nmessage A { required int32 b = 1; }", "proto.unsupported")]
    public async Task File_that_cannot_be_read_does_not_change_the_project(string content, string code)
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var before = project.Snapshot();

        var result = await project.Store.ImportAsync(project.Root, [new("bad.proto", content)], loaded.Revision, default);

        Assert.Equal(code, result.Errors[0].Code);
        Assert.Equal(before, project.Snapshot());
    }

    [Fact]
    public async Task Buf_agrees_with_every_breaking_field_change()
    {
        Func<IcdField, IcdField>[] edits =
        [
            f => f with { Name = "velocity" },
            f => f with { Type = "float" },
            f => f with { Cardinality = Cardinality.List },
            f => f with { Cardinality = Cardinality.Optional },
            f => f with { Group = "choice" },
        ];
        foreach (var edit in edits)
        {
            using var project = TestProject.FromExample();
            var loaded = await project.LoadAsync();
            var saved = await project.SaveAsync(loaded, TestProject.Edit(
                loaded.Draft, m => m with { Fields = [.. m.Fields.Select(f => f.Name == "temperature" ? edit(f) : f)] }, "oven"));

            var own = Comparison.Compare(saved.Published!, saved.Draft.Modules);
            var files = saved.Draft.Modules.ToDictionary(m => m.Path, m => File.ReadAllBytes(Path.Combine(project.Root, m.Path)));
            var other = await TestProject.Buf.FindBreakingAsync(files, File.ReadAllBytes(Path.Combine(project.Root, "baseline.binpb")), default);

            Assert.Contains(own, c => c.Impact == Impact.Breaking);
            Assert.Contains(other, i => i.Code == "proto.breaking");
        }
    }

    [Fact]
    public void Failed_transaction_restores_every_file()
    {
        using var project = TestProject.FromExample();
        var before = project.Read("icd.json");
        Directory.CreateDirectory(Path.Combine(project.Root, "blocked", "child"));
        var transaction = new FileTransaction(project.Root);
        transaction.Write("icd.json", "new"u8.ToArray());
        transaction.Write("added.txt", "new"u8.ToArray());
        transaction.Write("blocked", "new"u8.ToArray());

        Assert.ThrowsAny<Exception>(transaction.Commit);

        Assert.Equal(before, project.Read("icd.json"));
        Assert.False(File.Exists(Path.Combine(project.Root, "added.txt")));
        Assert.Empty(Directory.EnumerateFiles(project.Root, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Transaction_cannot_leave_the_project()
    {
        using var project = TestProject.FromExample();

        Assert.Throws<UnauthorizedAccessException>(() => new FileTransaction(project.Root).Write("../outside.txt", []));
    }

    [Fact]
    public async Task Save_works_with_a_separator_at_the_end_of_the_folder()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();

        var result = await project.Store.SaveAsync(
            project.Root + Path.DirectorySeparatorChar, DeleteTemperature(loaded.Draft), loaded.Revision, default);

        Assert.Empty(result.Errors);
        Assert.Contains("reserved \"temperature\";", project.Read(Module));
    }

    [Fact]
    public void Transaction_works_at_the_root_of_the_file_system()
    {
        using var project = TestProject.FromExample();
        var root = Path.GetPathRoot(project.Root)!;
        var transaction = new FileTransaction(root);

        transaction.Write(Path.GetRelativePath(root, Path.Combine(project.Root, "added.txt")).Replace('\\', '/'), "new"u8.ToArray());
        transaction.Commit();

        Assert.Equal("new", project.Read("added.txt"));
    }

    [Fact]
    public void Root_with_a_separator_does_not_allow_to_leave_it_or_to_follow_a_link()
    {
        using var project = TestProject.FromExample();
        using var other = new TestProject();
        Directory.CreateSymbolicLink(Path.Combine(project.Root, "link"), other.Root);
        var transaction = new FileTransaction(project.Root + Path.DirectorySeparatorChar);

        Assert.Throws<UnauthorizedAccessException>(() => transaction.Write("../outside.txt", []));
        Assert.Throws<UnauthorizedAccessException>(() => transaction.Write("link/file.txt", []));
    }

    private static IcdDraft DeleteTemperature(IcdDraft draft) =>
        TestProject.Edit(draft, m => m with { Fields = [.. m.Fields.Where(f => f.Name != "temperature")] }, "oven");
}

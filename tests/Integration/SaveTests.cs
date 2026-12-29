using Icd.Core;
using Icd.Core.Model;
using Icd.Core.Rules;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-004, ICD-020 and ICD-022.</summary>
public sealed class SaveTests
{
    private const string Module = "proto/navigation/v1/navigation.proto";

    [Fact]
    public async Task Deleting_a_published_field_retires_it_and_needs_a_major_version()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();

        var saved = await project.SaveAsync(loaded, DeleteSpeed(loaded.Draft));
        var tooSmall = await project.Store.PublishAsync(project.Root, "1.1.0", saved.Revision, default);
        var published = await project.Store.PublishAsync(project.Root, "2.0.0", saved.Revision, default);

        Assert.Contains("  reserved 2;\n  reserved \"speed\";\n", project.Read(Module));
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
            project.Root, TestProject.Edit(loaded.Draft, m => m with { Name = "not valid" }, "navigation"), loaded.Revision, default);

        Assert.Null(result.Value);
        Assert.Equal(before.Values, project.Snapshot().Values);
    }

    [Fact]
    public async Task Change_on_disk_is_a_conflict_and_is_kept()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        project.Write(Module, project.Read(Module).Replace("Speed over ground.", "Changed by someone else."));
        var before = project.Snapshot();

        var result = await project.Store.SaveAsync(project.Root, DeleteSpeed(loaded.Draft), loaded.Revision, default);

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
        var saved = await store.SaveAsync(project.Root, DeleteSpeed(loaded.Draft), loaded.Revision, default);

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

        var saved = await new ProjectStore(compiler).SaveAsync(project.Root, DeleteSpeed(loaded.Draft), loaded.Revision, default);

        Assert.Equal(FailureKind.Conflict, saved.Kind);
        Assert.StartsWith("// Someone else.", project.Read(Module));
    }

    [Fact]
    public async Task Breaking_change_that_only_the_compiler_finds_needs_a_major_version()
    {
        using var project = TestProject.FromExample();
        var loaded = await project.LoadAsync();
        var saved = await project.SaveAsync(loaded, TestProject.Edit(loaded.Draft, m => m with { Comment = "Other" }, "navigation"));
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
            Name = "comms", Path = "proto/comms/v1/comms.proto", Package = "comms.v1", Owner = "Radio",
            Messages = [new IcdMessage { Name = "Link", Fields = [new IcdField { Name = "position", Type = "common.v1.Position" }] }],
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
                loaded.Draft, m => m with { Fields = [.. m.Fields.Select(f => f.Name == "speed" ? edit(f) : f)] }, "navigation"));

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

    /// <summary>Uses <c>buf</c>, and lets a test change its answers.</summary>
    private sealed class CompilerDouble : IProtoCompiler
    {
        private readonly BufTool _buf = TestProject.Buf;
        private int _count;

        public Func<int, CompileResult, CompileResult> AfterCompile { get; set; } = (_, result) => result;

        public IReadOnlyList<Issue> Breaking { get; init; } = [];

        public Task<string?> VersionAsync(CancellationToken cancellationToken) => _buf.VersionAsync(cancellationToken);

        public async Task<CompileResult> CompileAsync(IReadOnlyDictionary<string, byte[]> files, CancellationToken cancellationToken) =>
            AfterCompile(++_count, await _buf.CompileAsync(files, cancellationToken));

        public Task<IReadOnlyList<Issue>> FindBreakingAsync(
            IReadOnlyDictionary<string, byte[]> files, byte[] baseline, CancellationToken cancellationToken) => Task.FromResult(Breaking);
    }

    private static IcdDraft DeleteSpeed(IcdDraft draft) =>
        TestProject.Edit(draft, m => m with { Fields = [.. m.Fields.Where(f => f.Name != "speed")] }, "navigation");
}

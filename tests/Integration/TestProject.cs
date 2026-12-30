using Icd.Core.Model;
using Icd.Host.Projects;
using Icd.Host.Tools;

namespace Icd.Integration.Tests;

/// <summary>A project in a temporary folder. The tests need <c>buf</c>; run <c>node build/get-tools.mjs</c> first.</summary>
internal sealed class TestProject : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("icd-int-").FullName;

    public static BufTool Buf { get; } =
        new(BufTool.Locate(Environment.GetEnvironmentVariable("PROTO_ICD_BUF"), AppContext.BaseDirectory));

    public ProjectStore Store { get; } = new(Buf);

    public static string Example
    {
        get
        {
            var directory = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(directory, "examples")))
            {
                directory = Path.GetDirectoryName(directory)!;
            }

            return Path.Combine(directory, "examples", "ground-station");
        }
    }

    public static TestProject FromExample()
    {
        var project = new TestProject();
        foreach (var file in Directory.EnumerateFiles(Example, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(project.Root, Path.GetRelativePath(Example, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        return project;
    }

    /// <summary>Creates a project with one module, <c>proto/a/v1/a.proto</c>.</summary>
    public static TestProject WithModule(string proto)
    {
        var project = new TestProject();
        project.Write("icd.json", """
            { "formatVersion": 1, "name": "Test", "version": "1.0.0", "modules": [ { "name": "a", "path": "proto/a/v1/a.proto" } ] }
            """);
        project.Write("proto/a/v1/a.proto", proto);
        return project;
    }

    public void Write(string path, string content)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    public string Read(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

    public Dictionary<string, string> Snapshot() =>
        Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToDictionary(f => f, f => $"{File.GetLastWriteTimeUtc(f).Ticks} {Convert.ToHexString(File.ReadAllBytes(f))}");

    public async Task<ProjectSnapshot> LoadAsync()
    {
        var result = await Store.LoadAsync(Root, default);
        Assert.Empty(result.Errors);
        return result.Value!;
    }

    public async Task<ProjectSnapshot> SaveAsync(ProjectSnapshot current, IcdDraft draft)
    {
        var result = await Store.SaveAsync(Root, draft, current.Revision, default);
        Assert.Empty(result.Errors);
        return result.Value!;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    /// <summary>Changes the first message of the module <c>a</c>, or of the module with the given name.</summary>
    public static IcdDraft Edit(IcdDraft draft, Func<IcdMessage, IcdMessage> edit, string module = "a") => draft with
    {
        Modules = [.. draft.Modules.Select(m => m.Name == module ? m with { Messages = [edit(m.Messages[0]), .. m.Messages.Skip(1)] } : m)],
    };
}

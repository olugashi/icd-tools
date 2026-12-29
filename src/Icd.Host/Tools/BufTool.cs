using System.ComponentModel;
using System.Text.Json;
using Icd.Core;
using Icd.Core.Proto;

namespace Icd.Host.Tools;

/// <summary>The result of compiling modules: a descriptor set, or the errors.</summary>
public sealed record CompileResult(byte[]? Image, IReadOnlyList<Issue> Errors);

/// <summary>Compiles and compares modules with <c>buf</c>. It works on copies in a temporary folder.</summary>
public sealed class BufTool(string executable)
{
    private const string BuildConfig = """{"version":"v1"}""";
    private const string BreakingConfig = """{"version":"v1","breaking":{"use":["FILE"]}}""";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>Finds <c>buf</c> next to the program, in a <c>tools</c> folder above it, or on the PATH.</summary>
    public static string Locate(string? configured, string baseDirectory)
    {
        if (!string.IsNullOrEmpty(configured))
        {
            return configured;
        }

        var name = OperatingSystem.IsWindows() ? "buf.exe" : "buf";
        for (var directory = new DirectoryInfo(baseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "tools", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return name;
    }

    public async Task<string?> VersionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await ProcessRunner.RunAsync(
                executable, Path.GetTempPath(), ["--version"], new Dictionary<string, string>(), Timeout, cancellationToken);
            return result.ExitCode == 0 ? result.Output.Trim() : null;
        }
        catch (Exception e) when (e is Win32Exception or TimeoutException)
        {
            return null;
        }
    }

    /// <summary>Compiles all modules together.</summary>
    /// <param name="files">File content by path, such as <c>proto/common/v1/common.proto</c>.</param>
    public Task<CompileResult> CompileAsync(IReadOnlyDictionary<string, byte[]> files, CancellationToken cancellationToken) =>
        InTemporaryFolder(files, async directory =>
        {
            var output = Path.Combine(directory, "image.binpb");
            var result = await RunAsync(
                directory, cancellationToken, "build", "proto", "--config", BuildConfig, "--error-format=json", "-o", output);
            return result.ExitCode == 0
                ? new CompileResult(await File.ReadAllBytesAsync(output, cancellationToken), [])
                : new CompileResult(null, ReadErrors(result, "proto.compile_error"));
        }, issue => new CompileResult(null, [issue]));

    /// <summary>Lists the changes that <c>buf</c> considers breaking.</summary>
    public Task<IReadOnlyList<Issue>> FindBreakingAsync(
        IReadOnlyDictionary<string, byte[]> files, byte[] baseline, CancellationToken cancellationToken) =>
        InTemporaryFolder(files, async directory =>
        {
            var against = Path.Combine(directory, "baseline.binpb");
            await File.WriteAllBytesAsync(against, baseline, cancellationToken);
            var result = await RunAsync(
                directory, cancellationToken,
                "breaking", "proto", "--against", against, "--config", BreakingConfig, "--error-format=json");
            return result.ExitCode == 0 ? [] : ReadErrors(result, "proto.breaking");
        }, issue => [issue]);

    private static async Task<T> InTemporaryFolder<T>(
        IReadOnlyDictionary<string, byte[]> files, Func<string, Task<T>> action, Func<Issue, T> failed)
    {
        var directory = Directory.CreateTempSubdirectory("icd-tools-").FullName;
        try
        {
            foreach (var (path, content) in files)
            {
                await Write(path, content);
            }

            await Write("proto/" + ProtoWriter.OptionsImport, System.Text.Encoding.UTF8.GetBytes(ProtoWriter.OptionsFile));
            return await action(directory);
        }
        catch (Win32Exception)
        {
            return failed(new Issue("tool.buf_missing", ""));
        }
        catch (TimeoutException e)
        {
            return failed(new Issue("tool.failed", "", e.Message));
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // A virus scanner can hold a file for a moment. The operating system cleans the temporary folder.
            }
        }

        async Task Write(string path, byte[] content)
        {
            var target = Path.Combine(directory, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllBytesAsync(target, content);
        }
    }

    private Task<ProcessResult> RunAsync(string directory, CancellationToken cancellationToken, params string[] arguments) =>
        ProcessRunner.RunAsync(
            executable, directory, arguments,
            new Dictionary<string, string> { ["BUF_CACHE_DIR"] = Path.Combine(directory, ".cache") },
            Timeout, cancellationToken);

    /// <summary>Reads one JSON object per line. Compile errors go to standard error, breaking changes to standard output.</summary>
    private static IReadOnlyList<Issue> ReadErrors(ProcessResult result, string code)
    {
        var issues = new List<Issue>();
        foreach (var line in (result.Output + "\n" + result.Error).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                using var json = JsonDocument.Parse(line);
                var root = json.RootElement;
                var location = root.TryGetProperty("path", out var path) ? path.GetString()!.Replace('\\', '/') : "";
                if (root.TryGetProperty("start_line", out var start))
                {
                    location += $":{start.GetInt32()}";
                }

                issues.Add(new Issue(code, location, root.GetProperty("message").GetString() ?? ""));
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                // Not an error object.
            }
        }

        return issues.Count > 0 ? issues : [new Issue("tool.failed", "", (result.Error + result.Output).Trim())];
    }
}

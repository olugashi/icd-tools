using System.Text.Json;
using Icd.Core.Projects;

namespace Icd.Host.Projects;

/// <summary>Remembers the projects folder between runs, and the open project during a run.</summary>
public sealed class Workspace(string settingsFile)
{
    private static readonly string[] SkippedFolders = ["node_modules", "bin", "obj"];
    private const int MaxDepth = 4;

    /// <summary>Allows one operation on the open project at a time.</summary>
    public SemaphoreSlim Lock { get; } = new(1, 1);

    public string? OpenProject { get; set; }

    public string? Root
    {
        get
        {
            try
            {
                var root = JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsFile))?.Root;
                return Directory.Exists(root) ? root : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        set
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsFile)!);
            File.WriteAllText(settingsFile, JsonSerializer.Serialize(new Settings(value)));
        }
    }

    public static string DefaultSettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
        "icd-tools", "settings.json");

    /// <summary>Finds the folders that contain an <c>icd.json</c> file.</summary>
    public static IReadOnlyList<string> FindProjects(string root)
    {
        var result = new List<string>();
        Visit(root, 0);
        return result;

        void Visit(string directory, int depth)
        {
            if (File.Exists(Path.Combine(directory, ProjectLoader.FileName)))
            {
                result.Add(directory);
                return;
            }

            if (depth < MaxDepth)
            {
                foreach (var child in SubFolders(directory))
                {
                    Visit(child, depth + 1);
                }
            }
        }
    }

    /// <summary>The visible folders inside a folder, without links.</summary>
    public static IEnumerable<string> SubFolders(string directory)
    {
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        };
        return Directory.EnumerateDirectories(directory, "*", options)
            .Where(d => !Path.GetFileName(d).StartsWith('.') && !SkippedFolders.Contains(Path.GetFileName(d)))
            .Order(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record Settings(string? Root);
}

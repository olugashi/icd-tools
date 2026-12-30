using Icd.Core;
using Icd.Core.Projects;

namespace Icd.Host.Projects;

/// <summary>A folder and the folders in it, for the folder dialog.</summary>
public sealed record FolderContent(string Path, string? Parent, IReadOnlyList<string> Folders);

/// <summary>Finds folders and projects on the computer.</summary>
public static class Folders
{
    private const int MaxDepth = 4;
    private static readonly string[] Skipped = ["node_modules", "bin", "obj"];

    /// <summary>Checks a path that the user chose. Returns null if it is the full path of a folder.</summary>
    /// <param name="property">The property of the request that contains the path.</param>
    public static Issue? Missing(string path, string property) =>
        Path.IsPathFullyQualified(path) && Directory.Exists(path) ? null : new Issue("folder.not_found", property, path);

    /// <param name="path">The full path of a folder, or nothing for the home folder of the user.</param>
    public static Outcome<FolderContent> Browse(string? path)
    {
        path = string.IsNullOrWhiteSpace(path) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : path;
        if (Missing(path, "path") is { } missing)
        {
            return Outcome<FolderContent>.Fail(missing);
        }

        path = Path.GetFullPath(path);
        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        var folders = SubFolders(path).ToList();

        // At the top of a Windows drive, offer the other drives.
        if (parent is null && OperatingSystem.IsWindows())
        {
            folders.AddRange(DriveInfo.GetDrives().Where(d => d.IsReady && d.Name != path).Select(d => d.Name));
        }

        return new FolderContent(path, parent, folders);
    }

    /// <summary>Creates a folder inside another one, and shows it.</summary>
    public static Outcome<FolderContent> Create(string parent, string name)
    {
        if (Missing(parent, "path") is { } missing)
        {
            return Outcome<FolderContent>.Fail(missing);
        }

        name = name.Trim();
        // The rules of Windows apply everywhere, so that a project can move to another computer.
        if (name == "" || name.EndsWith('.') || name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)))
        {
            return Outcome<FolderContent>.Fail(new Issue("folder.name_invalid", "name", name));
        }

        var path = Path.Combine(parent, name);
        if (Path.Exists(path))
        {
            return Outcome<FolderContent>.Fail(new Issue("folder.exists", "name", name));
        }

        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Outcome<FolderContent>.Fail(new Issue("folder.not_created", "name", name, e.Message));
        }

        return Browse(path);
    }

    /// <summary>Finds the folders that contain an <c>icd.json</c> file.</summary>
    public static IReadOnlyList<string> FindProjects(string root)
    {
        var result = new List<string>();
        Visit(root, 0);
        return result;

        void Visit(string directory, int depth)
        {
            if (File.Exists(Path.Combine(directory, ProjectFile.FileName)))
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
    private static IEnumerable<string> SubFolders(string directory)
    {
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        };
        return Directory.EnumerateDirectories(directory, "*", options)
            .Where(d => !Path.GetFileName(d).StartsWith('.') && !Skipped.Contains(Path.GetFileName(d)))
            .Order(StringComparer.OrdinalIgnoreCase);
    }
}

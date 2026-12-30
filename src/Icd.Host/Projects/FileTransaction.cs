namespace Icd.Host.Projects;

/// <summary>Replaces several files. If one of them fails, all files get their original content back.</summary>
public sealed class FileTransaction(string root)
{
    private const string TemporarySuffix = ".icd-tools.tmp";
    private readonly List<(string Path, byte[]? Content)> _changes = [];

    /// <param name="path">Path relative to the root, with forward slashes.</param>
    public void Write(string path, byte[] content) => _changes.Add((Resolve(path), content));

    public void Delete(string path) => _changes.Add((Resolve(path), null));

    public void Commit()
    {
        var originals = new List<(string Path, byte[]? Content)>();
        try
        {
            // Write everything first, so that a full disk is found before any file is replaced.
            foreach (var (path, content) in _changes)
            {
                if (content is not null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllBytes(path + TemporarySuffix, content);
                }
            }

            foreach (var (path, content) in _changes)
            {
                originals.Add((path, File.Exists(path) ? File.ReadAllBytes(path) : null));
                if (content is null)
                {
                    File.Delete(path);
                }
                else
                {
                    File.Move(path + TemporarySuffix, path, overwrite: true);
                }
            }
        }
        catch
        {
            foreach (var (path, content) in originals)
            {
                if (content is not null)
                {
                    File.WriteAllBytes(path, content);
                }
                else
                {
                    File.Delete(path);
                }
            }

            throw;
        }
        finally
        {
            foreach (var (path, _) in _changes)
            {
                File.Delete(path + TemporarySuffix);
            }
        }
    }

    /// <summary>Returns the full path. Rejects a path that leaves the root, directly or through a link.</summary>
    private string Resolve(string path)
    {
        var top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var full = Path.GetFullPath(Path.Combine(top, path));
        // The root of a drive or of the file system keeps its separator.
        var prefix = Path.EndsInDirectorySeparator(top) ? top : top + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException($"The path leaves the project folder: {path}");
        }

        for (var current = full; current.Length > top.Length; current = Path.GetDirectoryName(current)!)
        {
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.LinkTarget is not null)
            {
                throw new UnauthorizedAccessException($"The project contains a link, which is not supported: {path}");
            }
        }

        return full;
    }
}

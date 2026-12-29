using System.Security.Cryptography;
using System.Text;
using Icd.Core.Projects;
using Icd.Core.Proto;

namespace Icd.Host.Projects;

/// <summary>Reads the files of a project folder. It does not interpret the modules.</summary>
internal static class ProjectFolder
{
    public const string BaselineFile = "baseline.binpb";

    /// <summary>The content of modules by path.</summary>
    public static Dictionary<string, byte[]> ReadModules(string directory, IEnumerable<string> paths) =>
        paths.ToDictionary(p => p, p => File.ReadAllBytes(Path.Combine(directory, p)));

    /// <summary>The last published version, or null if there is none.</summary>
    public static async Task<byte[]?> ReadBaselineAsync(string directory, CancellationToken cancellationToken)
    {
        var file = Path.Combine(directory, BaselineFile);
        return File.Exists(file) ? await File.ReadAllBytesAsync(file, cancellationToken) : null;
    }

    /// <summary>Git can check <c>options.proto</c> out with Windows line endings. That is not a difference.</summary>
    public static bool HasCurrentOptions(string directory)
    {
        var file = Path.Combine(directory, OptionsProto.ProjectPath);
        return File.Exists(file) && File.ReadAllText(file).ReplaceLineEndings("\n") == OptionsProto.Content;
    }

    /// <summary>Identifies the content of the project file, the published version and the modules.</summary>
    public static string Revision(string directory, IEnumerable<string> modules)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in modules.Order(StringComparer.Ordinal).Prepend(BaselineFile).Prepend(ProjectFile.FileName))
        {
            var file = Path.Combine(directory, path);
            var content = File.Exists(file) ? SHA256.HashData(File.ReadAllBytes(file)) : [];
            hash.AppendData(Encoding.UTF8.GetBytes(path + "\0"));
            hash.AppendData(content);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }
}

using System.Text.Json;

namespace Icd.Host.Projects;

/// <summary>Remembers the choices of the user between runs. A damaged file counts as empty.</summary>
public sealed class SettingsFile(string file)
{
    /// <summary>The folder has the first name of the program, so that an update keeps the settings.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
        "icd-tools", "settings.json");

    /// <summary>The folder that contains the projects, if it still exists.</summary>
    public string? Root
    {
        get
        {
            var root = Read().Root;
            return Directory.Exists(root) ? root : null;
        }

        set => Write(Read() with { Root = value });
    }

    /// <summary>The folder of the last export of a project, if it still exists.</summary>
    public string? ExportFolder(string project) =>
        Read().ExportFolders?.GetValueOrDefault(project) is { } folder && Directory.Exists(folder) ? folder : null;

    public void RememberExport(string project, string folder)
    {
        var settings = Read();
        Write(settings with { ExportFolders = new(settings.ExportFolders ?? []) { [project] = folder } });
    }

    /// <summary>The user removed the project from the list. Its files are still there.</summary>
    public bool IsRemoved(string project) => Read().Removed?.Contains(Key(project), PathComparer) ?? false;

    public void SetRemoved(string project, bool removed)
    {
        if (IsRemoved(project) != removed)
        {
            var settings = Read();
            var others = (settings.Removed ?? []).Where(p => !PathComparer.Equals(p, Key(project)));
            Write(settings with { Removed = removed ? [.. others, Key(project)] : [.. others] });
        }
    }

    private static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static string Key(string project) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(project));

    private Settings Read()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new Settings(null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings(null);
        }
    }

    private void Write(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(settings));
    }

    private sealed record Settings(string? Root, Dictionary<string, string>? ExportFolders = null, List<string>? Removed = null);
}

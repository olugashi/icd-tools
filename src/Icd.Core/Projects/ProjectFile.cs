using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Icd.Core.Projects;

/// <summary>Writes the content of <c>icd.json</c>.</summary>
public static class ProjectFile
{
    public static string Write(string name, string version, IEnumerable<ModuleEntry> modules)
    {
        using var stream = new MemoryStream();
        var options = new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        using (var writer = new Utf8JsonWriter(stream, options))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", ProjectLoader.FormatVersion);
            writer.WriteString("name", name);
            writer.WriteString("version", version);
            writer.WriteStartArray("modules");
            foreach (var module in modules)
            {
                writer.WriteStartObject();
                writer.WriteString("name", module.Name);
                writer.WriteString("path", module.Path);
                if (!string.IsNullOrEmpty(module.Owner))
                {
                    writer.WriteString("owner", module.Owner);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}

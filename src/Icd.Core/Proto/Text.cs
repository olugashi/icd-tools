using System.Globalization;
using System.Text;

namespace Icd.Core.Proto;

/// <summary>Text helpers shared by the reader, the writer and the rules.</summary>
public static class Text
{
    /// <summary>The end of the name of the first enum value, which means that nothing was set.</summary>
    public const string UnspecifiedSuffix = "_UNSPECIFIED";

    private static readonly string[] EmptyWords = ["UNSPECIFIED", "NONE", "NA", "UNKNOWN"];

    /// <summary>The name of an enum value says that nothing was set, such as <c>NONE</c> or <c>MODE_NA</c>.</summary>
    public static bool MeansNothing(string name) => EmptyWords.Contains(name[(name.LastIndexOf('_') + 1)..], StringComparer.OrdinalIgnoreCase);

    /// <summary>The shortest text that gives the same number again, or an empty text for null.</summary>
    public static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Removes trailing spaces and the empty lines around a comment.</summary>
    public static string CleanComment(string comment)
    {
        var lines = comment.ReplaceLineEndings("\n").Split('\n').Select(l => l.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[0] == "")
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && lines[^1] == "")
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return string.Join('\n', lines);
    }

    /// <summary>Converts comment text from a descriptor, which keeps the space after <c>//</c>.</summary>
    internal static string FromSource(string comment) =>
        CleanComment(string.Join('\n', comment.ReplaceLineEndings("\n").Split('\n').Select(l => l.StartsWith(' ') ? l[1..] : l)));

    /// <summary>The JSON name that Protocol Buffers derives from a field name.</summary>
    public static string JsonName(string name)
    {
        var result = new StringBuilder();
        var upper = false;
        foreach (var c in name)
        {
            if (c == '_')
            {
                upper = true;
                continue;
            }

            result.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = false;
        }

        return result.ToString();
    }

    /// <summary>Converts <c>NavMode</c> to <c>NAV_MODE</c>.</summary>
    public static string UpperSnake(string name)
    {
        var result = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && name[i - 1] != '_'
                && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
            {
                result.Append('_');
            }

            result.Append(char.ToUpperInvariant(name[i]));
        }

        return result.ToString();
    }
}

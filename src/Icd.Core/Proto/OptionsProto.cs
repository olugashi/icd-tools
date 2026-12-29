namespace Icd.Core.Proto;

/// <summary>The file <c>options.proto</c>, which defines the ICD metadata. The tool writes it into each project.</summary>
public static class OptionsProto
{
    /// <summary>The path that modules use to import the file.</summary>
    public const string ImportPath = "icd/v1/options.proto";

    /// <summary>The path relative to <c>icd.json</c>.</summary>
    public const string ProjectPath = "proto/" + ImportPath;

    /// <summary>The number of both extensions in the file. See <c>docs/decisions/0004-custom-option-numbers.md</c>.</summary>
    internal const int ExtensionNumber = 50001;

    public static string Content { get; } = Read();

    private static string Read()
    {
        using var stream = typeof(OptionsProto).Assembly.GetManifestResourceStream("options.proto")!;
        return new StreamReader(stream).ReadToEnd().ReplaceLineEndings("\n");
    }
}

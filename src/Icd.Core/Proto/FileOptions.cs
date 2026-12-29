namespace Icd.Core.Proto;

/// <summary>The standard file options that the tool keeps, by their number in <c>FileOptions</c>.</summary>
internal static class FileOptions
{
    public static readonly IReadOnlyDictionary<int, string> Known = new SortedDictionary<int, string>
    {
        [1] = "java_package", [8] = "java_outer_classname", [10] = "java_multiple_files", [11] = "go_package",
        [23] = "deprecated", [36] = "objc_class_prefix", [37] = "csharp_namespace", [39] = "swift_prefix",
        [40] = "php_class_prefix", [41] = "php_namespace", [44] = "php_metadata_namespace", [45] = "ruby_package",
    };

    public static bool IsBoolean(string name) => name is "java_multiple_files" or "deprecated";
}

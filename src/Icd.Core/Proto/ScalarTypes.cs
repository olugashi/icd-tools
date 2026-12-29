namespace Icd.Core.Proto;

/// <summary>The scalar types of proto3 and the well-known types that the tool supports.</summary>
public static class ScalarTypes
{
    /// <summary>Scalar types by their number in <c>FieldDescriptorProto.Type</c>.</summary>
    internal static readonly IReadOnlyDictionary<int, string> ByNumber = new Dictionary<int, string>
    {
        [1] = "double", [2] = "float", [3] = "int64", [4] = "uint64", [5] = "int32", [6] = "fixed64",
        [7] = "fixed32", [8] = "bool", [9] = "string", [12] = "bytes", [13] = "uint32", [15] = "sfixed32",
        [16] = "sfixed64", [17] = "sint32", [18] = "sint64",
    };

    private static readonly HashSet<string> Names = [.. ByNumber.Values];

    /// <summary>Well-known types and the file that defines each one.</summary>
    public static readonly IReadOnlyDictionary<string, string> WellKnown = new Dictionary<string, string>
    {
        ["google.protobuf.Any"] = "google/protobuf/any.proto",
        ["google.protobuf.Duration"] = "google/protobuf/duration.proto",
        ["google.protobuf.Empty"] = "google/protobuf/empty.proto",
        ["google.protobuf.FieldMask"] = "google/protobuf/field_mask.proto",
        ["google.protobuf.Struct"] = "google/protobuf/struct.proto",
        ["google.protobuf.Value"] = "google/protobuf/struct.proto",
        ["google.protobuf.ListValue"] = "google/protobuf/struct.proto",
        ["google.protobuf.Timestamp"] = "google/protobuf/timestamp.proto",
        ["google.protobuf.BoolValue"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.BytesValue"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.DoubleValue"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.FloatValue"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.Int32Value"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.Int64Value"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.StringValue"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.UInt32Value"] = "google/protobuf/wrappers.proto",
        ["google.protobuf.UInt64Value"] = "google/protobuf/wrappers.proto",
    };

    public static bool IsScalar(string type) => Names.Contains(type);

    public static bool IsNumeric(string type) => IsScalar(type) && type is not ("bool" or "string" or "bytes");

    public static bool IsMapKey(string type) => IsScalar(type) && type is not ("double" or "float" or "bytes");
}

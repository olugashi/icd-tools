using Icd.Core.Model;
using Icd.Core.Rules;

namespace Icd.Core.Tests;

/// <summary>Builds small models for tests.</summary>
internal static class Sample
{
    public static IcdField Field(string name, int? number = null, string type = "int32") => new() { Name = name, Number = number, Type = type };

    public static IcdMessage Message(string name, params IcdField[] fields) => new() { Name = name, Fields = fields };

    public static IcdEnum Enum(string name, params (string Name, int? Number)[] values) =>
        new() { Name = name, Values = [.. values.Select(v => new IcdEnumValue { Name = v.Name, Number = v.Number })] };

    public static IcdModule Module(string name, params IcdMessage[] messages) =>
        new() { Name = name, Path = $"proto/{name}/v1/{name}.proto", Package = $"{name}.v1", Messages = messages };

    public static IcdDraft Draft(params IcdModule[] modules) => new("Example", modules);

    /// <summary>Normalizes one message against its published version.</summary>
    public static IcdMessage Normalize(IcdMessage message, IcdMessage? published = null) =>
        Normalizer.Normalize(Draft(Module("a", message)), published is null ? null : [Module("a", published)]).Modules[0].Messages[0];

    public static ValidationResult Validate(params IcdModule[] modules) => Validator.Validate(Draft(modules));
}

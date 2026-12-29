using Icd.Core.Model;

namespace Icd.Core.Proto;

/// <summary>Finds the types of a project by their full name.</summary>
public sealed class TypeIndex
{
    private readonly Dictionary<string, string> _files = [];
    private readonly HashSet<string> _symbols = [];

    public TypeIndex(IEnumerable<IcdModule> modules)
    {
        foreach (var (type, file) in ScalarTypes.WellKnown)
        {
            _files[type] = file;
            AddSymbol(type);
        }

        AddSymbol("icd.v1");
        foreach (var module in modules)
        {
            var file = ImportPath(module.Path);
            AddSymbol(module.Package);
            AddEnums(module.Package, module.Enums, file);
            AddMessages(module.Package, module.Messages, file);
        }
    }

    /// <summary>The import path of the file that defines a type, or null if there is no such type.</summary>
    public string? FileOf(string fullName) => _files.GetValueOrDefault(fullName);

    /// <summary>The path that other files use to import a module.</summary>
    public static string ImportPath(string modulePath) =>
        modulePath.StartsWith("proto/", StringComparison.Ordinal) ? modulePath["proto/".Length..] : modulePath;

    /// <summary>The shortest clear way to refer to a type from inside a message.</summary>
    public string Reference(string fullName, string package, string scope)
    {
        if (ScalarTypes.IsScalar(fullName) || !_files.ContainsKey(fullName))
        {
            return fullName;
        }

        if (fullName.StartsWith(package + ".", StringComparison.Ordinal))
        {
            // Try "Type", then "Outer.Type", up to the name relative to the package.
            var parts = fullName[(package.Length + 1)..].Split('.');
            for (var count = 1; count <= parts.Length; count++)
            {
                var candidate = string.Join('.', parts[^count..]);
                if (!ScalarTypes.IsScalar(candidate) && Resolve(candidate, scope) == fullName)
                {
                    return candidate;
                }
            }
        }

        return Resolve(fullName, scope) == fullName ? fullName : "." + fullName;
    }

    /// <summary>Resolves a name as the Protocol Buffers compiler does: innermost scope first.</summary>
    private string? Resolve(string name, string scope)
    {
        var first = name.Split('.')[0];
        for (var current = scope; ; current = current.Contains('.') ? current[..current.LastIndexOf('.')] : "")
        {
            var prefix = current == "" ? "" : current + ".";
            if (_symbols.Contains(prefix + first))
            {
                return _symbols.Contains(prefix + name) ? prefix + name : null;
            }

            if (current == "")
            {
                return null;
            }
        }
    }

    private void AddMessages(string scope, IEnumerable<IcdMessage> messages, string file)
    {
        foreach (var message in messages)
        {
            var name = $"{scope}.{message.Name}";
            _files[name] = file;
            AddSymbol(name);
            foreach (var member in message.Fields.Select(f => f.Name).Concat(message.Groups.Select(g => g.Name)))
            {
                AddSymbol($"{name}.{member}");
            }

            AddEnums(name, message.Enums, file);
            AddMessages(name, message.Messages, file);
        }
    }

    private void AddEnums(string scope, IEnumerable<IcdEnum> enums, string file)
    {
        foreach (var item in enums)
        {
            _files[$"{scope}.{item.Name}"] = file;
            AddSymbol($"{scope}.{item.Name}");
            foreach (var value in item.Values)
            {
                AddSymbol($"{scope}.{value.Name}");
            }
        }
    }

    private void AddSymbol(string name)
    {
        for (; _symbols.Add(name) && name.Contains('.'); name = name[..name.LastIndexOf('.')])
        {
        }
    }
}

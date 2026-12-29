using System.Globalization;
using Icd.Core.Model;

namespace Icd.Core.Rules;

/// <summary>The effect of a change on programs that use the published version.</summary>
public enum Impact
{
    /// <summary>Only the documentation changed.</summary>
    Documentation,

    /// <summary>Something was added. Existing programs keep working.</summary>
    Addition,

    /// <summary>Existing programs can stop working.</summary>
    Breaking,
}

/// <param name="Code">What changed, such as <c>field.removed</c>.</param>
/// <param name="Path">The full name of the changed element, such as <c>navigation.v1.PositionReport.speed</c>.</param>
public sealed record Change(string Code, Impact Impact, string Module, string Path, string? Before = null, string? After = null);

/// <summary>Lists the differences between two versions of the modules. See <c>docs/compatibility.md</c>.</summary>
public static class Comparison
{
    public static IReadOnlyList<Change> Compare(IReadOnlyList<IcdModule> before, IReadOnlyList<IcdModule> after)
    {
        var changes = new List<Change>();
        foreach (var (old, current) in Pair(before, after, m => m.Path))
        {
            var run = new Run((current ?? old)!.Name, changes);
            if (old is null || current is null)
            {
                run.Exists("module", old is null, (current ?? old)!.Package);
                continue;
            }

            run.Value("module.package", Impact.Breaking, current.Package, old.Package, current.Package);
            run.Value("module.options", Impact.Breaking, current.Package, Options(old), Options(current));
            run.Value("module.comment", Impact.Documentation, current.Package, old.Comment, current.Comment);
            run.Value("module.header", Impact.Documentation, current.Package, old.Header, current.Header);
            if (old.Package == current.Package)
            {
                run.Types(old.Messages, current.Messages, old.Enums, current.Enums, current.Package);
            }
        }

        return changes;

        static string Options(IcdModule module) => string.Join(", ", module.Options.Select(o => $"{o.Name} = {o.Value}"));
    }

    /// <summary>Pairs the elements with the same key. Deleted elements come last.</summary>
    private static IEnumerable<(T? Old, T? Current)> Pair<T, TKey>(IReadOnlyList<T> before, IReadOnlyList<T> after, Func<T, TKey> key)
        where T : class where TKey : notnull
    {
        var old = before.DistinctBy(key).ToDictionary(key);
        foreach (var item in after)
        {
            old.Remove(key(item), out var match);
            yield return (match, item);
        }

        foreach (var item in before.Where(i => old.ContainsKey(key(i))))
        {
            yield return (item, null);
        }
    }

    private sealed class Run(string module, List<Change> changes)
    {
        public void Exists(string kind, bool added, string path) =>
            changes.Add(new Change($"{kind}.{(added ? "added" : "removed")}", added ? Impact.Addition : Impact.Breaking, module, path));

        public void Value(string code, Impact impact, string path, string before, string after)
        {
            if (before != after)
            {
                changes.Add(new Change(code, impact, module, path, before, after));
            }
        }

        public void Types(
            IReadOnlyList<IcdMessage> oldMessages, IReadOnlyList<IcdMessage> messages,
            IReadOnlyList<IcdEnum> oldEnums, IReadOnlyList<IcdEnum> enums, string scope)
        {
            foreach (var (old, current) in Pair(oldMessages, messages, m => m.Name))
            {
                var path = $"{scope}.{(current ?? old)!.Name}";
                if (old is null || current is null)
                {
                    Exists("message", old is null, path);
                }
                else
                {
                    Message(old, current, path);
                }
            }

            foreach (var (old, current) in Pair(oldEnums, enums, e => e.Name))
            {
                var path = $"{scope}.{(current ?? old)!.Name}";
                if (old is null || current is null)
                {
                    Exists("enum", old is null, path);
                }
                else
                {
                    Enum(old, current, path);
                }
            }
        }

        private void Message(IcdMessage old, IcdMessage current, string path)
        {
            Value("message.comment", Impact.Documentation, path, old.Comment, current.Comment);
            Value("message.deprecated", Impact.Documentation, path, $"{old.Deprecated}", $"{current.Deprecated}");
            Sending(old.Info, current.Info, path);
            Retired(old.Reserved, current.Reserved, path);

            foreach (var (before, after) in Pair(old.Fields, current.Fields, f => f.Number ?? 0))
            {
                var at = $"{path}.{(after ?? before)!.Name}";
                if (before is null || after is null)
                {
                    Exists("field", before is null, at);
                    continue;
                }

                Value("field.renamed", Impact.Breaking, at, before.Name, after.Name);
                Value("field.type", Impact.Breaking, at, Type(before), Type(after));
                Value("field.group", Impact.Breaking, at, before.Group ?? "", after.Group ?? "");
                Value("field.comment", Impact.Documentation, at, before.Comment, after.Comment);
                Value("field.deprecated", Impact.Documentation, at, $"{before.Deprecated}", $"{after.Deprecated}");
                Value("field.unit", Impact.Documentation, at, before.Unit, after.Unit);
                Value("field.min", Impact.Documentation, at, Number(before.Min), Number(after.Min));
                Value("field.max", Impact.Documentation, at, Number(before.Max), Number(after.Max));
            }

            var kept = old.Fields.Select(f => f.Number).Intersect(current.Fields.Select(f => f.Number)).ToHashSet();
            if (!old.Fields.Select(f => f.Number).Where(kept.Contains).SequenceEqual(current.Fields.Select(f => f.Number).Where(kept.Contains)))
            {
                changes.Add(new Change("message.reordered", Impact.Documentation, module, path));
            }

            Value("message.groups", Impact.Documentation, path, Groups(old), Groups(current));
            Types(old.Messages, current.Messages, old.Enums, current.Enums, path);

            static string Groups(IcdMessage message) =>
                string.Join("\n", message.Groups.Where(g => g.Comment != "").Select(g => $"{g.Name}: {g.Comment}"));
        }

        private void Sending(MessageInfo? old, MessageInfo? current, string path)
        {
            if (old is null || current is null)
            {
                // A receiver no longer gets a message that became a structure.
                if (old is not null || current is not null)
                {
                    changes.Add(new Change(
                        old is null ? "message.now_sent" : "message.now_structure",
                        old is null ? Impact.Addition : Impact.Breaking, module, path));
                }

                return;
            }

            Value("message.source", Impact.Documentation, path, old.Source, current.Source);
            Value("message.target", Impact.Documentation, path, old.Target, current.Target);
            Value("message.rate", Impact.Documentation, path, Number(old.RateHz), Number(current.RateHz));

            // Setting an address for the first time breaks nobody.
            Value("message.exchange", old.Exchange == "" ? Impact.Documentation : Impact.Breaking, path, old.Exchange, current.Exchange);
            Value("message.routing_key", old.RoutingKey == "" ? Impact.Documentation : Impact.Breaking, path, old.RoutingKey, current.RoutingKey);
        }

        private void Enum(IcdEnum old, IcdEnum current, string path)
        {
            Value("enum.comment", Impact.Documentation, path, old.Comment, current.Comment);
            Value("enum.deprecated", Impact.Documentation, path, $"{old.Deprecated}", $"{current.Deprecated}");
            Retired(old.Reserved, current.Reserved, path);
            foreach (var (before, after) in Pair(old.Values, current.Values, v => v.Number ?? 0))
            {
                var at = $"{path}.{(after ?? before)!.Name}";
                if (before is null || after is null)
                {
                    Exists("value", before is null, at);
                    continue;
                }

                Value("value.renamed", Impact.Breaking, at, before.Name, after.Name);
                Value("value.comment", Impact.Documentation, at, before.Comment, after.Comment);
                Value("value.deprecated", Impact.Documentation, at, $"{before.Deprecated}", $"{after.Deprecated}");
            }
        }

        private void Retired(Reserved old, Reserved current, string path)
        {
            var lost = old.Names.Except(current.Names)
                .Concat(old.Numbers.Where(r => !current.Numbers.Any(c => c.From <= r.From && r.To <= c.To)).Select(r => $"{r.From}-{r.To}"))
                .ToList();
            if (lost.Count > 0)
            {
                changes.Add(new Change("retired.released", Impact.Breaking, module, path, string.Join(", ", lost)));
            }
        }

        private static string Type(IcdField field) => field.Cardinality switch
        {
            Cardinality.Map => $"map<{field.KeyType}, {field.Type}>",
            Cardinality.Single => field.Type,
            _ => $"{field.Cardinality.ToString().ToLowerInvariant()} {field.Type}",
        };

        private static string Number(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "";
    }
}

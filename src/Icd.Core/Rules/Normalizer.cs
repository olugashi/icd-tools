using Icd.Core.Model;
using Icd.Core.Proto;

namespace Icd.Core.Rules;

/// <summary>
/// Completes a draft: assigns missing numbers, reserves what was deleted since the last publish,
/// and keeps the fields of a group together.
/// </summary>
public static class Normalizer
{
    public static IcdDraft Normalize(IcdDraft draft, IReadOnlyList<IcdModule>? published) =>
        draft with { Modules = [.. draft.Modules.Select(m => Module(m, published?.FirstOrDefault(p => p.Path == m.Path)))] };

    /// <summary>Cleans the comments. This is done on save only, because it would disturb typing.</summary>
    public static IcdDraft CleanComments(IcdDraft draft)
    {
        return draft with
        {
            Modules = [.. draft.Modules.Select(m => m with
            {
                Header = Text.CleanComment(m.Header),
                Comment = Text.CleanComment(m.Comment),
                Messages = [.. m.Messages.Select(Clean)],
                Enums = [.. m.Enums.Select(CleanEnum)],
            })],
        };

        static IcdMessage Clean(IcdMessage message) => message with
        {
            Comment = Text.CleanComment(message.Comment),
            Fields = [.. message.Fields.Select(f => f with { Comment = Text.CleanComment(f.Comment) })],
            Groups = [.. message.Groups.Select(g => g with { Comment = Text.CleanComment(g.Comment) })],
            Messages = [.. message.Messages.Select(Clean)],
            Enums = [.. message.Enums.Select(CleanEnum)],
        };

        static IcdEnum CleanEnum(IcdEnum item) => item with
        {
            Comment = Text.CleanComment(item.Comment),
            Values = [.. item.Values.Select(v => v with { Comment = Text.CleanComment(v.Comment) })],
        };
    }

    private static IcdModule Module(IcdModule module, IcdModule? published) => module with
    {
        Messages = Messages(module.Messages, published?.Messages),
        Enums = Enums(module.Enums, published?.Enums),
    };

    private static List<IcdMessage> Messages(IReadOnlyList<IcdMessage> messages, IReadOnlyList<IcdMessage>? published) =>
        [.. messages.Select(m => Message(m, published?.FirstOrDefault(p => p.Name == m.Name)))];

    private static List<IcdEnum> Enums(IReadOnlyList<IcdEnum> enums, IReadOnlyList<IcdEnum>? published) =>
        [.. enums.Select(e => Enum(e, published?.FirstOrDefault(p => p.Name == e.Name)))];

    private static IcdMessage Message(IcdMessage message, IcdMessage? published)
    {
        var reserved = Reserve(
            message.Reserved,
            published?.Reserved,
            published?.Fields.Select(f => (f.Name, Number: f.Number!.Value)),
            [.. message.Fields.Where(f => f.Number is not null).Select(f => f.Number!.Value)],
            [.. message.Fields.Select(f => f.Name)]);

        var next = NextNumber(message.Fields.Select(f => f.Number), reserved, 1);
        var fields = new List<IcdField>();
        foreach (var field in GroupTogether(message.Fields))
        {
            var complete = field with
            {
                Group = field.Cardinality == Cardinality.Single && field.Group != "" ? field.Group : null,
                KeyType = field.Cardinality == Cardinality.Map ? field.KeyType ?? "string" : null,
            };
            if (complete.Number is null)
            {
                next = FieldNumbers.SkipReserved(next);
                complete = complete with { Number = next++ };
            }

            fields.Add(complete);
        }

        return message with
        {
            Fields = fields,
            Groups = [.. fields.Where(f => f.Group is not null).Select(f => f.Group!).Distinct()
                .Select(name => message.Groups.FirstOrDefault(g => g.Name == name) ?? new FieldGroup(name))],
            Reserved = reserved,
            Messages = Messages(message.Messages, published?.Messages),
            Enums = Enums(message.Enums, published?.Enums),
        };
    }

    private static IEnumerable<IcdField> GroupTogether(IReadOnlyList<IcdField> fields)
    {
        var done = new HashSet<string>();
        foreach (var field in fields)
        {
            if (field.Group is null or "" || field.Cardinality != Cardinality.Single)
            {
                yield return field;
            }
            else if (done.Add(field.Group))
            {
                foreach (var member in fields.Where(f => f.Group == field.Group && f.Cardinality == Cardinality.Single))
                {
                    yield return member;
                }
            }
        }
    }

    private static IcdEnum Enum(IcdEnum item, IcdEnum? published)
    {
        var values = item.Values.ToList();
        if (values.Count == 0)
        {
            values.Add(new IcdEnumValue { Name = Text.UpperSnake(item.Name) + Text.UnspecifiedSuffix, Number = 0 });
        }

        var reserved = Reserve(
            item.Reserved,
            published?.Reserved,
            published?.Values.Select(v => (v.Name, Number: v.Number!.Value)),
            [.. values.Where(v => v.Number is not null).Select(v => v.Number!.Value)],
            [.. values.Select(v => v.Name)]);

        var next = NextNumber(values.Select(v => v.Number), reserved, 0);
        return item with
        {
            Values = [.. values.Select(v => v.Number is null ? v with { Number = next++ } : v)],
            Reserved = reserved,
        };
    }

    private static int NextNumber(IEnumerable<int?> used, Reserved reserved, int first)
    {
        // A range that ends at the maximum leaves no room above it, so it does not move the next number.
        var ends = reserved.Numbers.Select(r => r.To).Where(n => n < FieldNumbers.Max);
        return Math.Max(first, used.Select(n => n ?? -1).Concat(ends).Where(n => n < int.MaxValue).DefaultIfEmpty(-1).Max() + 1);
    }

    /// <summary>
    /// Keeps every published reservation, and reserves published members whose number is gone.
    /// A name is reserved only if it is no longer used, so that an attempt to reuse it is found by the validator.
    /// </summary>
    private static Reserved Reserve(
        Reserved current, Reserved? published, IEnumerable<(string Name, int Number)>? members,
        HashSet<int> usedNumbers, HashSet<string> usedNames)
    {
        if (published is null)
        {
            return current with { Numbers = Merge(current.Numbers) };
        }

        var deleted = members!.Where(m => !usedNumbers.Contains(m.Number)).ToList();
        return new Reserved
        {
            Numbers = Merge([.. current.Numbers, .. published.Numbers, .. deleted.Select(m => new NumberRange(m.Number, m.Number))]),
            Names = [.. current.Names.Concat(published.Names).Concat(deleted.Select(m => m.Name)).Distinct()],
        };
    }

    private static List<NumberRange> Merge(IEnumerable<NumberRange> ranges)
    {
        var result = new List<NumberRange>();
        foreach (var range in ranges.OrderBy(r => r.From).ThenBy(r => r.To))
        {
            if (result.Count > 0 && range.From <= (long)result[^1].To + 1)
            {
                result[^1] = result[^1] with { To = Math.Max(result[^1].To, range.To) };
            }
            else
            {
                result.Add(range);
            }
        }

        return result;
    }
}

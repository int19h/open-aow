using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Tree;

namespace Aow.Formats.Mapping;

/// <summary>
/// The document of a list of values whose positions are players, races or spheres. It is an object
/// keyed by their names, such as <c>{"Player[1]": 5}</c>. The tree keeps the list. The schema gives
/// the names of the keys in <c>keys</c>, with these facts.
/// <list type="bullet">
/// <item><c>first</c>: the number of the first position, 0 without it.</item>
/// <item><c>leaves</c>: a value that the document leaves out. Without it the document has each position.</item>
/// <item><c>count</c>: the length of the list, when it is always the same. Otherwise the list ends
/// with the last key, and another length is residue.</item>
/// </list>
/// </summary>
internal sealed class TableKeys
{
    private const string Count = "count";

    private readonly NumberNames _names;
    private readonly int _first;
    private readonly JsonValue? _leaves;
    private readonly int? _fixedCount;

    private TableKeys(NumberNames names, int first, JsonValue? leaves, int? fixedCount)
    {
        _names = names;
        _first = first;
        _leaves = leaves;
        _fixedCount = fixedCount;
    }

    internal static TableKeys? Parse(JsonValue? source, string path)
        => source is null ? null
            : source is JsonObject facts && NumberNames.Parse(facts["names"], path) is { } names
            ? new TableKeys(names, first: (int)((facts["first"] as JsonInteger)?.Value ?? 0), leaves: facts["leaves"], fixedCount: (int?)(facts[Count] as JsonInteger)?.Value)
            : throw new InvalidOperationException($"{path} keys is an object with names.");

    /// <summary>The number that a member of a table names.</summary>
    internal static int NumberOf(JsonMember member, NumberNames names, DocumentSite at, string table)
        => names.Read(new JsonString(member.Name) { Span = member.NameSpan }, at.Context, at.Path, member: $"A key of {table}") is JsonInteger { Value: >= 0 and <= int.MaxValue } number
            ? (int)number.Value
            : throw at.Fail(Codes.Range, message: $"{table} has no place for \"{member.Name}\".", at: member.Value, value: member.Name);

    /// <summary>The table of a list, and the residue of the list with its length when the table does not give it.</summary>
    internal (JsonObject Table, JsonValue? Original) Write(JsonArray list, JsonValue? original)
    {
        JsonObject table = new();
        for (int index = 0; index < list.Items.Count; index++)
        {
            if (!IsLeftOut(list.Items[index]))
            {
                _ = table.Add(Key(index), list.Items[index]);
            }
        }

        if (_fixedCount is null && list.Items is [.., var last] && IsLeftOut(last))
        {
            JsonObject residue = new();
            residue.Members.AddRange((original as JsonObject)?.Members ?? []);
            original = residue.Add(Count, new JsonInteger(list.Items.Count));
        }

        return (table, original);
    }

    /// <summary>The list of a table.</summary>
    internal JsonValue Read(JsonValue value, DocumentSite site)
    {
        // An empty list reads as an empty table.
        if (value is JsonArray { Items.Count: 0 })
        {
            return value;
        }

        string name = site.MemberName ?? "The value";
        JsonObject table = value as JsonObject ?? throw site.Mismatch($"{name} is an object with a member for each {_names.Kind ?? "name"}, such as \"{Key(0)}\".", at: value);
        SortedDictionary<int, JsonMember> items = [];
        foreach (JsonMember member in table.Members)
        {
            DocumentSite at = site.ForName(member.Name);
            int position = NumberOf(member, _names, at, table: name) - _first;
            if (position < 0 || position >= (_fixedCount ?? site.Context.Limits.CollectionItems))
            {
                throw at.Fail(Codes.Range, message: $"{name} has no place for \"{member.Name}\".", at: member.Value, value: member.Name);
            }

            if (!items.TryAdd(position, member))
            {
                throw at.Fail(Codes.Duplicate, message: $"{name} has {member.Name} twice.", at: member.Value, value: member.Name);
            }
        }

        int count = _fixedCount ?? (items.Count == 0 ? 0 : items.Keys.Max() + 1);
        if (_fixedCount is null && (site.Original as JsonObject)?[Count] is JsonInteger stored && stored.Value > count && stored.Value <= site.Context.Limits.CollectionItems)
        {
            count = (int)stored.Value;
        }

        JsonArray list = new() { Span = table.Span };
        for (int index = 0; index < count; index++)
        {
            list.Items.Add(items.TryGetValue(index, out JsonMember? member) ? member.Value
                : _leaves ?? throw site.Fail(Codes.MissingMember, message: $"{name} has {Key(items.Keys.Max())} without {Key(index)}.", at: value, value: null, constraint: string.Create(CultureInfo.InvariantCulture, handler: $"a value for each of {count}")));
        }

        return list;
    }

    private bool IsLeftOut(JsonValue item) => _leaves is not null && JsonComparison.Same(item, _leaves);

    private string Key(int position) => ((JsonString)_names.NameOf(position + _first)).Value;
}

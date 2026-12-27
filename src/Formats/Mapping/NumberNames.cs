using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Formats.Tree;

namespace Aow.Formats.Mapping;

/// <summary>
/// The names that the document has for the numbers of a member. The tree and the original format
/// keep the numbers. A list holds the name of each of its numbers.
/// The schema gives the names in <c>names</c>: a list of names from 0 up, or an object with one or
/// more of these members.
/// <list type="bullet">
/// <item><c>catalog</c>: a catalog of the game (<see cref="CatalogNames"/>). A number that no entry has stands in
/// brackets, such as <c>UnitKind[64]</c>.</item>
/// <item><c>enum</c>: an enum of the game. A number that no value has is a number.</item>
/// <item><c>also</c>: names with their numbers.</item>
/// <item><c>flag</c>: the number 1 is <c>true</c>.</item>
/// <item><c>engines</c>: another catalog for the files of an engine. The map of a battle has other objects than the world.</item>
/// <item><c>library</c>: the member of the object with the name of a library. The catalog names the
/// entries of the system library only.</item>
/// </list>
/// </summary>
internal sealed class NumberNames
{
    private readonly Lock _gate = new();
    private readonly Func<NameSource> _create;
    private readonly bool _isSet;
    private readonly string? _library;
    private readonly (string Engine, NumberNames Names)[] _engines;
    private volatile NameSource? _source;

    private NumberNames(Func<NameSource> create, bool isSet, string? library, (string Engine, NumberNames Names)[] engines)
    {
        _engines = engines;
        _create = create;
        _isSet = isSet;
        _library = library;
    }

    /// <param name="source">The <c>names</c> of a member in the schema.</param>
    /// <param name="path">The member, for a message about the schema.</param>
    /// <param name="isSet">Whether the member is a set of numbers. The reader then takes them in any order.</param>
    internal static NumberNames? Parse(JsonValue? source, string path, bool isSet = false)
    {
        if (source is null)
        {
            return null;
        }

        if (source is JsonArray list)
        {
            (string, long)[] names = [.. list.Items.Select(static (name, number) => (((JsonString)name).Value, (long)number))];
            return new NumberNames(() => new NameSource(names, subject: null, numberWord: null, acceptsNumber: false), isSet, library: null, engines: []);
        }

        JsonObject facts = source as JsonObject ?? throw new InvalidOperationException($"{path} names is a list or an object.");
        foreach (JsonMember member in facts.Members)
        {
            if (member.Name is not ("catalog" or "enum" or "also" or "flag" or "library" or "engines"))
            {
                throw new InvalidOperationException($"{path} names has the unknown member {member.Name}.");
            }
        }

        string? catalog = (facts["catalog"] as JsonString)?.Value;
        string? enumName = (facts["enum"] as JsonString)?.Value;
        (string, long)[] also = [.. (facts["also"] as JsonObject)?.Members.Select(static member => (member.Name, ((JsonInteger)member.Value).Value)) ?? []];
        (string, NumberNames)[] engines = [.. (facts["engines"] as JsonObject)?.Members.Select(member
            => (member.Name, new NumberNames(() => Create(((JsonString)member.Value).Value, enumName: null, also), isSet, library: null, engines: []))) ?? []];
        bool isFlag = facts["flag"] is JsonBoolean { Value: true };
        return new NumberNames(() => isFlag ? new NameSource([], subject: null, numberWord: null, acceptsNumber: true) { IsFlag = true } : Create(catalog, enumName, also), isSet, library: (facts["library"] as JsonString)?.Value, engines);
    }

    private NameSource Source
    {
        get
        {
            if (_source is null)
            {
                lock (_gate)
                {
                    _source ??= _create();
                }
            }

            return _source;
        }
    }

    /// <summary>The names in the files of one engine.</summary>
    internal NumberNames For(string engine)
    {
        foreach ((string name, NumberNames names) in _engines)
        {
            if (name == engine)
            {
                return names;
            }
        }

        return this;
    }

    /// <summary>Whether the number 0 is an entry with a name.</summary>
    internal bool NamesZero => Source.Find(0) is not null;

    /// <summary>The document value of a number. The value is shared and nothing changes it.</summary>
    internal JsonValue NameOf(long number) => Source.NameOf(number);

    /// <summary>The document value of a member. A list is a new list.</summary>
    internal JsonValue Write(JsonValue value, DocumentSite site)
    {
        NameSource source = Source;
        bool isNamed = _library is null || IsSystemLibrary((site.Parent?.Find(_library) as StringNode)?.Value);
        return Write(value, site, source, isNamed);
    }

    private static JsonValue Write(JsonValue value, DocumentSite site, NameSource source, bool isNamed)
    {
        if (value is JsonArray list)
        {
            JsonArray names = new();
            _ = names.Items.EnsureCapacity(list.Items.Count);
            foreach (JsonValue item in list.Items)
            {
                names.Items.Add(Write(item, site, source, isNamed));
            }

            return names;
        }

        return value is not JsonInteger number ? value
            : !isNamed ? source.Unnamed(number.Value)
            : source.AcceptsNumber || source.NumberWord is not null || source.Find(number.Value) is not null ? source.NameOf(number.Value)
            : throw site.Fail(Codes.Range, message: $"{site.Property?.Name} is a number without a name.", value: Text(number.Value), constraint: $"0 to {source.Names.Count - 1}");
    }

    /// <summary>The value of a member with the numbers in place of the names. A list is a new list.</summary>
    internal JsonValue Read(JsonValue value, EncodeContext context, DocumentNodePath path, string member)
    {
        NameSource source = Source;
        if (value is not JsonArray list)
        {
            return ReadOne(value, context, path, member, source);
        }

        JsonArray numbers = new() { Span = list.Span };
        _ = numbers.Items.EnsureCapacity(list.Items.Count);
        for (int index = 0; index < list.Items.Count; index++)
        {
            JsonValue item = list.Items[index];
            numbers.Items.Add(item is JsonArray && !_isSet ? Read(item, context, path: path.Item(index), member) : ReadOne(item, context, path: path.Item(index), member, source));
        }

        if (_isSet)
        {
            OrderSet(numbers, context, path, member);
        }

        return numbers;
    }

    /// <summary>The numbers of a list of names, without the names that the source does not have. A message about such a name comes from <see cref="Read"/>.</summary>
    internal IEnumerable<long> Known(JsonArray names)
        => names.Items.OfType<JsonString>().Select(name => Source.NumberOf(name.Value)).OfType<long>();

    private static JsonInteger ReadOne(JsonValue value, EncodeContext context, DocumentNodePath path, string member, NameSource source)
    {
        return value is JsonString text && !source.IsFlag
            ? source.NumberOf(text.Value) is long number
                ? new JsonInteger(number) { Span = value.Span }
                : throw context.Fail(Codes.UnknownName, message: $"\"{text.Value}\" is not {source.Subject ?? $"a value of {member}"}.{NearestNames.Sentence(text.Value, source.Names)}", at: value, path)
            : source.AcceptsNumber && value is JsonInteger plain ? plain
            : source.IsFlag && value is JsonBoolean flag ? new JsonInteger(flag.Value ? 1 : 0) { Span = value.Span }
            : throw context.Fail(Codes.Type, message: source.IsFlag ? $"{member} is true or false." : $"{member} is the name of {source.Subject ?? "a value"}, such as \"{source.Names.FirstOrDefault()}\".", at: value, path, value: value.KindName);
    }

    /// <summary>Puts a set into the order of its numbers, which the tree has. The reader takes it in any order.</summary>
    private static void OrderSet(JsonArray numbers, EncodeContext context, DocumentNodePath path, string member)
    {
        List<JsonValue> items = numbers.Items;
        bool isOrdered = true;
        for (int index = 1; index < items.Count && isOrdered; index++)
        {
            isOrdered = Number(items[index - 1]) < Number(items[index]);
        }

        if (isOrdered)
        {
            return;
        }

        HashSet<long> seen = [];
        for (int index = 0; index < items.Count; index++)
        {
            if (!seen.Add(Number(items[index])))
            {
                throw context.Fail(Codes.Duplicate, message: $"{member} has the same name twice.", at: items[index], path: path.Item(index));
            }
        }

        items.Sort(static (left, right) => Number(left).CompareTo(Number(right)));

        static long Number(JsonValue value) => ((JsonInteger)value).Value;
    }

    private static NameSource Create(string? catalog, string? enumName, (string Name, long Number)[] also)
    {
        if (catalog is not null)
        {
            NameCatalog names = CatalogNames.Require(catalog);
            return new NameSource([.. names.Entries.Select(static entry => (entry.Name, (long)entry.Number)), .. also], names.Subject, names.NumberWord, acceptsNumber: false);
        }

        IEnumerable<(string, long)> values = enumName is null ? [] : EnumCatalog.Require(enumName, file: null, path: "").ByValue.Select(static entry => (entry.Value, entry.Key));
        return new NameSource([.. values, .. also], subject: null, numberWord: null, acceptsNumber: true);
    }

    // The system library has no name of its own in the older files.
    private static bool IsSystemLibrary(string? library) => library is null or "" or "SystemLibrary";

    private static string Text(long number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The names of a member and their numbers, once they are looked up.</summary>
    private sealed class NameSource
    {
        private static readonly JsonBoolean s_true = new(true);

        private readonly Dictionary<string, long> _numbers = [with(StringComparer.Ordinal)];
        private readonly Dictionary<long, JsonString> _names = [];

        internal NameSource((string Name, long Number)[] entries, string? subject, string? numberWord, bool acceptsNumber)
        {
            Subject = subject;
            NumberWord = numberWord;
            AcceptsNumber = acceptsNumber;
            foreach ((string name, long number) in entries)
            {
                _numbers.Add(name, number);
                _names.Add(number, new JsonString(name));
            }

            Names = [.. entries.Select(static entry => entry.Name)];
        }

        internal IReadOnlyList<string> Names { get; }

        internal string? Subject { get; }

        internal string? NumberWord { get; }

        /// <summary>Whether a number without a name stands in the document as a number.</summary>
        internal bool AcceptsNumber { get; }

        /// <summary>Whether the number is 1 for true and 0 for false.</summary>
        internal bool IsFlag { get; init; }

        internal JsonValue? Find(long number) => IsFlag && number == 1 ? s_true : _names.GetValueOrDefault(number);

        internal JsonValue NameOf(long number) => Find(number) ?? Unnamed(number);

        internal JsonValue Unnamed(long number) => NumberWord is null ? new JsonInteger(number) : new JsonString($"{NumberWord}[{Text(number)}]");

        /// <summary>The number of a name, or of a number in brackets behind the word of the catalog.</summary>
        internal long? NumberOf(string name)
            => _numbers.TryGetValue(name, out long number) ? number
                : NumberWord is not null
                    && name.Length > NumberWord.Length + 2
                    && name.StartsWith(NumberWord, comparisonType: StringComparison.Ordinal)
                    && name[NumberWord.Length] == '['
                    && name[^1] == ']'
                    && int.TryParse(name.AsSpan((NumberWord.Length + 1)..^1), style: NumberStyles.AllowLeadingSign, provider: CultureInfo.InvariantCulture, result: out int stated)
                ? stated
                : null;
    }
}

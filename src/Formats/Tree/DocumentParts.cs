using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Rtl;

namespace Aow.Formats.Tree;

/// <summary>
/// What the objects of one document share while it is read or written: the ids that are in use, and
/// the pool of the battles. A map in a campaign is a document of its own.
/// </summary>
internal sealed class DocumentParts
{
    /// <summary>The member of the root that holds the pool.</summary>
    internal const string PoolName = "CombatLogbooks";

    private const string PooledClass = "CombatLogbook";

    private readonly Dictionary<(string Kind, long Number), DocumentNodePath> _places = [];
    private readonly List<(ObjectNode Node, JsonObject Document)> _written = [];
    private readonly JsonObject? _stored;
    private readonly DocumentNodePath _storedPath;

    /// <param name="root">The root of a document that is read, or null for one that is written.</param>
    /// <param name="site">The site of the root.</param>
    internal DocumentParts(JsonObject? root, DocumentSite site)
    {
        _storedPath = site.Path.Member(PoolName);
        _stored = root?[PoolName] switch
        {
            null => null,
            JsonObject pool => pool,
            JsonValue other => throw site.ForName(PoolName).Mismatch($"{PoolName} is an object with a member for each battle, such as \"{Key(1)}\".", at: other),
        };
        foreach (JsonMember member in _stored?.Members ?? [])
        {
            if (!IsKey(member.Name))
            {
                throw site.At(_storedPath.Member(member.Name), element: false).Fail(Codes.UnknownMember, message: $"\"{member.Name}\" is no battle of {PoolName}. Write it as \"{Key(1)}\".", at: member.Value, value: member.Name);
            }
        }
    }

    /// <summary>
    /// Keeps the place of an object that lives in the game, and warns about a second one of the kind
    /// with the same number. The game repairs such a file as it loads: a later unit, item or structure
    /// takes a free number, and each reference finds the first one. A number below 0 is none, and so
    /// is 0 for each kind but the ones with <paramref name="countsZero"/>.
    /// </summary>
    internal void AddPlace(string kind, long number, bool countsZero, DocumentSite site)
    {
        if (number >= (countsZero ? 0 : 1) && !_places.TryAdd((kind, number), site.Path))
        {
            string file = site.Context.File is null ? "" : $"{site.Context.File}: ";
            HostLog.Warning(RtlHost.Logger, text: string.Create(CultureInfo.InvariantCulture, handler: $"{file}{kind}[{number}] stands twice, at {_places[(kind, number)]} and at {site.Path}."));
        }
    }

    /// <summary>
    /// The name of a battle in the pool. Each player who saw it has a logbook of his own, and two
    /// logbooks are one entry when all of their content is the same.
    /// </summary>
    internal JsonString NameOf(ObjectNode logbook, DocumentSite site)
    {
        for (int index = 0; index < _written.Count; index++)
        {
            if (_written[index].Node.ValueEquals(logbook))
            {
                return new JsonString(Key(index + 1));
            }
        }

        string key = Key(_written.Count + 1);
        SchemaClass schemaClass = DocumentBackend.RequireClass(site, name: logbook.ClassName ?? PooledClass, family: PooledClass, at: null);
        _written.Add((logbook, DocumentBackend.WriteObject(logbook, schemaClass, site: site.At(_storedPath.Member(key), element: false), created: true, defaultClass: PooledClass)));
        return new JsonString(key);
    }

    /// <summary>The logbook that a name of the pool means. Each call gives a tree of its own, so no two events share an object.</summary>
    internal ObjectNode Read(JsonValue value, DocumentSite site)
    {
        JsonString name = value as JsonString ?? throw site.Mismatch($"{site.MemberName} is the name of a battle in {PoolName}, such as \"{Key(1)}\".", at: value);
        DocumentSite at = site.At(_storedPath.Member(name.Value), element: false);
        return _stored?[name.Value] switch
        {
            JsonObject logbook => DocumentBackend.ReadObject(logbook, schemaClass: DocumentBackend.RequireClass(at, name: (logbook["$class"] as JsonString)?.Value ?? PooledClass, family: PooledClass, at: logbook), site: at, created: true, defaultClass: PooledClass),
            null => throw site.Fail(Codes.Reference, message: $"{_storedPath} has no \"{name.Value}\".", at: value, value: name.Value),
            JsonValue other => throw at.Mismatch($"An item of {PoolName} is an object.", at: other),
        };
    }

    /// <summary>Writes the pool into the root of the document.</summary>
    internal void WriteTo(JsonObject root)
    {
        if (_written.Count == 0)
        {
            return;
        }

        JsonObject pool = new();
        for (int index = 0; index < _written.Count; index++)
        {
            _ = pool.Add(Key(index + 1), _written[index].Document);
        }

        _ = root.Add(PoolName, pool);
    }

    private static bool IsKey(string name)
        => name.StartsWith($"{PooledClass}[", comparisonType: StringComparison.Ordinal) && name.EndsWith(']')
            && int.TryParse(name.AsSpan(PooledClass.Length + 1, length: name.Length - PooledClass.Length - 2), style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out int number) && name == Key(number);

    private static string Key(int number) => string.Create(CultureInfo.InvariantCulture, handler: $"{PooledClass}[{number}]");
}

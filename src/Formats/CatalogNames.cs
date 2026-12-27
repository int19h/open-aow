namespace Aow.Formats;

/// <summary>
/// The permanent names of one catalog of the game, such as the unit kinds, and the numbers that the
/// original format has for them.
/// </summary>
/// <param name="Subject">What a name of the catalog is, with its article, such as "a unit kind".</param>
/// <param name="NumberWord">The word before a number that no entry has, such as UnitKind in <c>UnitKind[64]</c>.</param>
/// <param name="Entries">The names in the order of the catalog.</param>
public sealed record NameCatalog(string Subject, string NumberWord, IReadOnlyList<(string Name, int Number)> Entries)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("NameCatalog does not support identity hashing on the game thread (issue 417).");
}

/// <summary>The name catalogs of the game, by the name that the schema has for them. Aow.Game registers them.</summary>
public static class CatalogNames
{
    private static readonly Dictionary<string, NameCatalog> s_catalogs = [with(StringComparer.Ordinal)];

    public static void Register(string name, NameCatalog catalog)
    {
        lock (s_catalogs)
        {
            if (!s_catalogs.TryAdd(name, catalog))
            {
                throw new InvalidOperationException($"The name catalog {name} is registered twice.");
            }
        }
    }

    internal static NameCatalog Require(string name)
    {
        // The load of the game registers the catalogs and takes the lock, so it stays outside of it.
        return Find(name)
            ?? (UnitAssembly.EnsureLoaded() ? Find(name) : null)
            ?? throw new InvalidOperationException($"The name catalog {name} is not registered. Aow.Game registers it.");
    }

    private static NameCatalog? Find(string name)
    {
        lock (s_catalogs)
        {
            return s_catalogs.GetValueOrDefault(name);
        }
    }
}

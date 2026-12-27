namespace Aow.Formats.Mapping;

/// <summary>What a message says about a name that nothing has: the names that are allowed, or the ones that are spelled like it.</summary>
internal static class NearestNames
{
    /// <summary>The most names that a message lists in full.</summary>
    private const int FullListCount = 12;

    /// <summary>The most names that a message gives when it does not list them all.</summary>
    private const int NearestCount = 3;

    /// <summary>The sentence about the names that stand in place of <paramref name="wrong"/>. It starts with a space, and it is empty when no name is near.</summary>
    internal static string Sentence(string wrong, IReadOnlyCollection<string> names)
    {
        if (names.Count <= FullListCount)
        {
            return names.Count == 0 ? "" : $" The names are {Quoted(names)}.";
        }

        int limit = Math.Max(2, wrong.Length / 3);
        string[] nearest = [.. names.Select(name => (Name: name, Distance: Distance(wrong, name)))
            .Where(candidate => candidate.Distance <= limit)
            .OrderBy(static candidate => candidate.Distance)
            .ThenBy(static candidate => candidate.Name, comparer: StringComparer.Ordinal)
            .Take(NearestCount)
            .Select(static candidate => candidate.Name)];
        return nearest.Length == 0 ? "" : $" Nearest: {Quoted(nearest)}.";
    }

    // The part behind the last period counts as a name with one mistake, so "Archer" finds "Human.Archer".
    private static int Distance(string wrong, string name)
    {
        int period = name.LastIndexOf('.');
        int whole = EditDistance(wrong, name);
        return period < 0 ? whole : Math.Min(whole, 1 + EditDistance(wrong, name[(period + 1)..]));
    }

    // The number of characters to insert, remove or replace. The case of a letter does not count.
    private static int EditDistance(string left, string right)
    {
        int[] previous = [.. Enumerable.Range(0, count: right.Length + 1)];
        int[] current = new int[right.Length + 1];
        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= right.Length; j++)
            {
                int replaced = previous[j - 1] + (char.ToUpperInvariant(left[i - 1]) == char.ToUpperInvariant(right[j - 1]) ? 0 : 1);
                current[j] = Math.Min(replaced, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }

    private static string Quoted(IEnumerable<string> names) => string.Join(", ", values: names.Select(static name => $"\"{name}\""));
}

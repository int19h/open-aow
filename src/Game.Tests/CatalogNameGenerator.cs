using Aow.Game.Catalog;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Tests;

internal static class CatalogNameGenerator
{
    // The words of the game data that are no name of a race.
    private static readonly Dictionary<string, string> s_races = new(StringComparer.Ordinal)
    {
        ["Elven"] = "Elf",
        ["Dwarven"] = "Dwarf",
        ["Lizard"] = "Lizardman",
        ["HighMen"] = "Highman",
    };

    // The first of two words is the name of the race. Two words without a race are one name.
    internal static IReadOnlyList<string> ForUnits(IReadOnlyList<UnitResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(resource => CatalogName.ForUnit(resource).Split('.') is [var first, var second]
            ? RaceName(first) is { } race ? $"{race}.{second}" : first + second
            : CatalogName.ForUnit(resource))];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => RaceWord(resource.Race, findRace: findRace)).ToArray());
        return names;
    }

    internal static IReadOnlyList<string> ForHeroResources(IReadOnlyList<HeroResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(CatalogName.ForHeroResource)];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => CatalogName.Slug(resource.HeroType.ToString())).ToArray());
        for (int index = 0; index < names.Length; index++)
        {
            names[index] = names[index] == "Leader.Leader"
                ? $"{RaceWord(resources[index].Race, findRace)}.Leader"
                : names[index].Split('.') is [var first, var second] && RaceName(first) is { } race ? $"{race}.{second}" : names[index];
        }

        return names;
    }

    private static string? RaceName(string word)
        => s_races.GetValueOrDefault(word) ?? (CatalogMaps.Races.OriginalIndexOf(word) is null ? null : word);

    private static string RaceWord(int race, Func<int, RaceResource?> findRace)
        => race is 255 or -1 ? "None" : findRace(race) is { } resource ? CatalogName.ForRace(resource) : "";

    private static void AppendWithinCollisions(string[] names, IReadOnlyList<string> suffixes)
    {
        Dictionary<string, List<int>> groups = [with(OrdinalTextComparer.Instance)];
        for (int index = 0; index < names.Length; index++)
        {
            if (!groups.TryGetValue(names[index], out List<int>? indexes))
            {
                groups[names[index]] = indexes = [];
            }

            indexes.Add(index);
        }

        string[] groupNames = [.. names];
        for (int first = 0; first < names.Length; first++)
        {
            List<int> indexes = groups[groupNames[first]];
            if (indexes.Count < 2 || indexes[0] != first)
            {
                continue;
            }

            foreach (int index in indexes)
            {
                if (suffixes[index].Length != 0)
                {
                    names[index] += $".{suffixes[index]}";
                }
            }
        }
    }
}

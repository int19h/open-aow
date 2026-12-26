using Aow.Game.Catalog;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Tests;

internal static class CatalogNameGenerator
{
    internal static IReadOnlyList<string> ForUnits(IReadOnlyList<UnitResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(CatalogName.ForUnit)];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => RaceWord(resource.Race, findRace: findRace)).ToArray());
        return names;
    }

    internal static IReadOnlyList<string> ForHeroResources(IReadOnlyList<HeroResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(CatalogName.ForHeroResource)];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => CatalogName.Slug(resource.HeroType.ToString())).ToArray());
        AppendWithinCollisions(names, suffixes: resources.Select(resource => RaceWord(resource.Race, findRace: findRace)).ToArray());
        return names;
    }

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

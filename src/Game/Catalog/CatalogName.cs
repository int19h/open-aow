using System.Text;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl.Host;

namespace Aow.Game.Catalog;

/// <summary>Data-derived local names. Published base-game spellings live in the mapping CSVs.</summary>
public static class CatalogName
{
    public static string Slug(string? text)
    {
        StringBuilder result = new();
        StringBuilder current = new();
        foreach (char character in text ?? "")
        {
            if (character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                _ = current.Append(character);
            }
            else
            {
                AppendPiece(result, current: current);
            }
        }

        AppendPiece(result, current: current);
        return result.ToString();
    }

    public static string ForUnit(UnitResource resource)
    {
        string name = Slug(resource.Name);
        string nickname = Slug(resource.Nickname);
        return name.Length != 0 && nickname.Length != 0
            ? $"{name}.{nickname}"
            : name.Length != 0 ? name : nickname.Length != 0 ? nickname : ClassStem(resource.GetType());
    }

    public static string ForUnitEntry(UnitResource resource)
    {
        if (resource.Owner is UnitResourceList catalog)
        {
            List<UnitResource> resources = Rows(catalog.Count, get: index => catalog[index]);
            int index = resources.FindIndex(candidate => ReferenceEquals(candidate, resource));
            if (index >= 0)
            {
                return ForUnits(resources, findRace: resource.GetEngine().GamePack.RaceResources.FindRaceResource)[index];
            }
        }

        return ForUnit(resource);
    }

    public static string ForRace(RaceResource resource)
        => NonEmpty(Slug(resource.Name), type: resource.GetType());

    public static string ForHeroResource(HeroResource resource)
        => NonEmpty(Slug(resource.Name), type: resource.GetType());

    public static string ForHeroResourceEntry(HeroResource resource)
    {
        if (resource.Owner is HeroResourceList catalog)
        {
            List<HeroResource> resources = Rows(catalog.Count, get: index => catalog[index]);
            int index = resources.FindIndex(candidate => ReferenceEquals(candidate, resource));
            if (index >= 0)
            {
                return ForHeroResources(resources, findRace: resource.GetEngine().GamePack.RaceResources.FindRaceResource)[index];
            }
        }

        return ForHeroResource(resource);
    }

    public static string ForLibraryHero(Hero hero)
        => NonEmpty(Slug(hero.HeroName), type: hero.GetType());

    public static string ForItem(Item item)
        => NonEmpty(Slug(item.OwnerName), type: item.GetType());

    public static string ForText(TextControlItem item)
        => NonEmpty(Slug(item.Name), type: item.GetType());

    public static string RaceWord(int race, Func<int, RaceResource?> findRace)
        => race is 255 or -1 ? "None" : findRace(race) is { } resource ? ForRace(resource) : "";

    public static IReadOnlyList<string> ForUnits(IReadOnlyList<UnitResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(ForUnit)];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => RaceWord(resource.Race, findRace: findRace)).ToArray());
        return names;
    }

    public static IReadOnlyList<string> ForHeroResources(IReadOnlyList<HeroResource> resources, Func<int, RaceResource?> findRace)
    {
        string[] names = [.. resources.Select(ForHeroResource)];
        AppendWithinCollisions(names, suffixes: resources.Select(resource => Slug(resource.HeroType.ToString())).ToArray());
        AppendWithinCollisions(names, suffixes: resources.Select(resource => RaceWord(resource.Race, findRace: findRace)).ToArray());
        return names;
    }

    private static List<T> Rows<T>(int count, Func<int, T?> get) where T : class
    {
        List<T> rows = [];
        for (int index = 0; index < count; index++)
        {
            if (get(index) is { } resource)
            {
                rows.Add(resource);
            }
        }

        return rows;
    }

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

    private static string NonEmpty(string name, Type type) => name.Length != 0 ? name : ClassStem(type);

    private static string ClassStem(Type type)
    {
        string stem = type.Name;
        foreach (string suffix in new[] { ".Resource", "MapObjectResource", "Resource" })
        {
            if (HasSuffix(stem, suffix: suffix) && stem.Length != suffix.Length)
            {
                stem = stem[..^suffix.Length];
                break;
            }
        }

        string result = Slug(stem);
        return result.Length != 0 ? result : "Row";
    }

    private static void AppendPiece(StringBuilder result, StringBuilder current)
    {
        if (current.Length == 0)
        {
            return;
        }

        string piece = current.ToString();
        bool allCapitals = piece.Length > 1 && piece.All(static character => character is not (>= 'a' and <= 'z'));
        _ = result.Append(Upper(piece[0]));
        foreach (char character in piece[1..])
        {
            _ = result.Append(allCapitals ? Lower(character) : character);
        }

        _ = current.Clear();
    }

    private static bool HasSuffix(string stem, string suffix)
    {
        if (stem.Length < suffix.Length)
        {
            return false;
        }

        for (int index = 0; index < suffix.Length; index++)
        {
            if (stem[stem.Length - suffix.Length + index] != suffix[index])
            {
                return false;
            }
        }

        return true;
    }

    private static char Upper(char character) => character switch
    {
        'a' => 'A',
        'b' => 'B',
        'c' => 'C',
        'd' => 'D',
        'e' => 'E',
        'f' => 'F',
        'g' => 'G',
        'h' => 'H',
        'i' => 'I',
        'j' => 'J',
        'k' => 'K',
        'l' => 'L',
        'm' => 'M',
        'n' => 'N',
        'o' => 'O',
        'p' => 'P',
        'q' => 'Q',
        'r' => 'R',
        's' => 'S',
        't' => 'T',
        'u' => 'U',
        'v' => 'V',
        'w' => 'W',
        'x' => 'X',
        'y' => 'Y',
        'z' => 'Z',
        _ => character,
    };

    private static char Lower(char character) => character switch
    {
        'A' => 'a',
        'B' => 'b',
        'C' => 'c',
        'D' => 'd',
        'E' => 'e',
        'F' => 'f',
        'G' => 'g',
        'H' => 'h',
        'I' => 'i',
        'J' => 'j',
        'K' => 'k',
        'L' => 'l',
        'M' => 'm',
        'N' => 'n',
        'O' => 'o',
        'P' => 'p',
        'Q' => 'q',
        'R' => 'r',
        'S' => 's',
        'T' => 't',
        'U' => 'u',
        'V' => 'v',
        'W' => 'w',
        'X' => 'x',
        'Y' => 'y',
        'Z' => 'z',
        _ => character,
    };
}

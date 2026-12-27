using System.Text;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;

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

    public static string ForFace(FaceResource resource) => ClassStem(resource.GetType());

    public static string ForUnitGraphics(UnitGraphicsResource resource)
        => NonEmpty(Slug(resource.Name), type: resource.GetType());

    public static string ForItemGraphics(ItemGraphics resource)
        => NonEmpty(Slug(resource.ItemType.ToString()), type: resource.GetType());

    public static string ForRace(RaceResource resource)
        => NonEmpty(Slug(resource.Name), type: resource.GetType());

    public static string ForHeroResource(HeroResource resource)
        => NonEmpty(Slug(resource.Name), type: resource.GetType());

    public static string ForLibraryHero(Hero hero)
        => NonEmpty(Slug(hero.HeroName), type: hero.GetType());

    public static string ForItem(Item item)
        => NonEmpty(Slug(item.OwnerName), type: item.GetType());

    public static string ForText(TextControlItem item)
        => NonEmpty(Slug(item.Name), type: item.GetType());

    public static string ForMapObject(MapObjectResource resource, bool combat)
    {
        string name = NonEmpty(Slug(resource.Name), type: resource.GetType());
        return combat ? $"Combat.{name}" : name;
    }

    public static string ForRow(MappingTable table, int position, string derivedName)
        => table.NameOf(position) ?? $"{derivedName}.{position}";

    public static CatalogKey? ForLibraryEntry(
        MappingTable table,
        int libraryId,
        bool systemLibrary,
        string? modId,
        string derivedName,
        string? library = null)
    {
        if (libraryId == -1)
        {
            return null;
        }

        if (systemLibrary && table.NameOf(libraryId, library: library) is { } tableName)
        {
            return new(CatalogKey.BaseModId, Name: tableName);
        }

        string name = $"{derivedName}.{libraryId}";
        return systemLibrary
            ? new(CatalogKey.BaseModId, Name: name)
            : modId?.Length > 0 ? new(modId, Name: name) : null;
    }

    private static string NonEmpty(string name, Type type) => name.Length != 0 ? name : ClassStem(type);

    private static string ClassStem(Type type)
        => ClassStem(type.DeclaringType is null ? type.Name : $"{type.DeclaringType.Name}.{type.Name}");

    private static string ClassStem(string className)
    {
        string stem = className;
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

    private static char Upper(char character) => character is >= 'a' and <= 'z' ? (char)(character - 'a' + 'A') : character;
    private static char Lower(char character) => character is >= 'A' and <= 'Z' ? (char)(character - 'A' + 'a') : character;
}

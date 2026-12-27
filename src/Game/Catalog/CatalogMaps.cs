using Aow.Formats;

namespace Aow.Game.Catalog;

/// <summary>The committed mappings of the base game. A mod entry has no row in these tables.</summary>
public static class CatalogMaps
{
    public static MappingTable Abilities { get; } = MappingTable.Load("abilities.csv");
    public static MappingTable Spells { get; } = MappingTable.Load("spells.csv");
    public static MappingTable CityEnchantments { get; } = MappingTable.Load("city-enchantments.csv");
    public static MappingTable ProductionOrders { get; } = MappingTable.Load("production-orders.csv");
    public static MappingTable ConstructionControls { get; } = MappingTable.Load("construction-controls.csv");
    public static MappingTable DiplomaticProposals { get; } = MappingTable.Load("diplomatic-proposals.csv");
    public static MappingTable Units { get; } = MappingTable.Load("units.csv");
    public static MappingTable Races { get; } = MappingTable.Load("races.csv");
    public static MappingTable Items { get; } = MappingTable.Load("items.csv");
    public static MappingTable Heroes { get; } = MappingTable.Load("heroes.csv");
    public static MappingTable HeroLibrary { get; } = MappingTable.Load("hero-library.csv");
    public static MappingTable Text { get; } = MappingTable.Load("text.csv");
    public static MappingTable MapObjects { get; } = MappingTable.Load("map-objects.csv");
    public static MappingTable Faces { get; } = MappingTable.Load("faces.csv");
    public static MappingTable UnitGraphics { get; } = MappingTable.Load("unit-graphics.csv");
    public static MappingTable ItemGraphics { get; } = MappingTable.Load("item-graphics.csv");

    /// <summary>Gives the names to the document form, which writes them in place of the original indexes.</summary>
    internal static void RegisterNames()
    {
        Register("units", subject: "a unit kind", numberWord: "UnitKind", table: Units);
        Register("heroes", subject: "a hero kind", numberWord: "HeroKind", table: Heroes);
        Register("libraryHeroes", subject: "a hero of the library", numberWord: "LibraryHero", table: HeroLibrary);
        Register("items", subject: "an item kind", numberWord: "ItemKind", table: Items);
        Register("races", subject: "a race", numberWord: "Race", table: Races);
        Register("spells", subject: "a spell", numberWord: "Spell", table: Spells);
        Register("abilities", subject: "an ability", numberWord: "Ability", table: Abilities);
        Register("constructionControls", subject: "a construction control", numberWord: "ConstructionControl", table: ConstructionControls);
        Register("faces", subject: "a face", numberWord: "Face", table: Faces);
        Register("unitGraphics", subject: "a picture of a unit", numberWord: "UnitGraphics", table: UnitGraphics);
        Register("itemGraphics", subject: "a picture of an item", numberWord: "ItemGraphics", table: ItemGraphics);
        Register("mapObjects", subject: "an object of the world map", numberWord: "MapObject", table: MapObjects, library: "scenario");
        Register("battleObjects", subject: "an object of a battle map", numberWord: "MapObject", table: MapObjects, library: "combat");
    }

    private static void Register(string name, string subject, string numberWord, MappingTable table, string? library = null)
        => CatalogNames.Register(name, catalog: new NameCatalog(subject, numberWord, Entries: [.. table.Rows.Where(row => library is null || row.Library == library).Select(static row => (row.Name, row.OriginalIndex))]));
}

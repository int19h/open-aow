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
}

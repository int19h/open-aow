namespace Aow.Game.Catalog;

/// <summary>One base-game row. The original index is format state, not a part of the name.</summary>
public sealed class MappingTableRow
{
    internal MappingTableRow(string name, int originalIndex, string? library)
    {
        Name = name;
        OriginalIndex = originalIndex;
        Library = library;
    }

    public string Name { get; }
    public int OriginalIndex { get; }
    public string? Library { get; }
}

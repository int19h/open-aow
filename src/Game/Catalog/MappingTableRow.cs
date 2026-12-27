namespace Aow.Game.Catalog;

/// <summary>One base-game row. The original index is format state, not a part of the name.</summary>
public sealed class MappingTableRow
{
    internal MappingTableRow(string name, int originalIndex, string? library, string? list, int? resourceId)
    {
        Name = name;
        OriginalIndex = originalIndex;
        Library = library;
        List = list;
        ResourceId = resourceId;
    }

    public string Name { get; }
    public int OriginalIndex { get; }
    public string? Library { get; }
    public string? List { get; }
    public int? ResourceId { get; }
}

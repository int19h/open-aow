namespace Aow.Game.Catalog;

/// <summary>One base-game row. The original index is format state, not a part of the name.</summary>
public sealed record class MappingTableRow(string Name, int OriginalIndex, string? Library)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("MappingTableRow does not support identity hashing on the game thread (issue 417).");
}

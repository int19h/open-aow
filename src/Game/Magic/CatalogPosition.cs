namespace Aow.Game.Magic;

/// <summary>
/// The place of an entry in the walk of its catalog: the entries of the base game in the order of
/// the original, then the entries of each mod in load order and declaration order.
/// It orders, and it does not identify. Another list of mods gives other places, so an own document
/// stores the <see cref="CatalogKey"/> and never this value.
/// Its hash is the hash of the number, which is the same in every process.
/// </summary>
public readonly record struct CatalogPosition(int Slot) : IComparable<CatalogPosition>
{
    public int CompareTo(CatalogPosition other) => Slot.CompareTo(other.Slot);
}

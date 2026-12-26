using Aow.Engine.Collections;

namespace Aow.Game.Units;

/// <summary>Unit catalog references with the original list default retained at the persistence boundary.</summary>
public sealed class UnitReferenceList
{
    public List<UnitReference> Items { get; } = [];
    public int Default { get; set; } = -1;
    public int Count => Items.Count;

    public UnitReference GetUnit(int index)
        => Items.ItemOrDefault(index, defaultValue: new UnitReference(Default));
}

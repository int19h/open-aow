// Translated from AoWE.pas.

using Aow.Rtl.Host;

namespace Aow.Game.World.Structures;

// City and place production controls in the order structures register them. With the emulation
// switch off, one control has one slot and removal deletes every older duplicate.
public sealed class ProductionControlList : IDisposable
{
    private readonly List<ProductionControl> _items = [];

    public int Count => _items.Count;

    // Structur.PAS:929
    public ProductionControl this[int index] => _items[index];

    public int Add(ProductionControl control)
    {
        int existing = IndexOf(control);
        if (!GateSwitches.EmulateOriginalBugs && existing >= 0)
        {
            return existing;
        }

        _items.Add(control);
        return _items.Count - 1;
    }

    public int IndexOf(ProductionControl control) => _items.IndexOf(control);

    public int Remove(ProductionControl control)
    {
        int first = IndexOf(control);
        if (GateSwitches.EmulateOriginalBugs)
        {
            if (first >= 0)
            {
                _items.RemoveAt(first);
            }

            return first;
        }

        for (int index = _items.Count - 1; index >= 0; index--)
        {
            if (ReferenceEquals(_items[index], control))
            {
                _items.RemoveAt(index);
            }
        }

        return first;
    }

    // Removes the control at currentIndex and inserts it at newIndex. A move toward the front uses the
    // index after the removal, which is the same index the caller passed.
    public void Move(int currentIndex, int newIndex)
    {
        ProductionControl control = _items[currentIndex];
        _items.RemoveAt(currentIndex);
        _items.Insert(index: newIndex, item: control);
    }

    public void Dispose() => _items.Clear();
}

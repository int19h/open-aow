// Translated from HSEngine.pas.
using Aow.Engine.Nodes;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// Engine's value list (Classes.TList adapted to a value type, with a default item for new and
// out-of-range items), the list code of TXYLList. MapCoordinateList holds locations, PathStepList
// the steps of a path and UnitPositionControl the unit positions of a combat map.
public class DefaultItemList<TItem> : Persistent, IReadOnlyList<TItem> where TItem : struct, IEquatable<TItem>
{
    private TItem[] _list = [];
    private int _count;
    private int _capacity;

    // HSEngine.pas:1673
    internal TItem Get(int index) => index < 0 || index >= _count ? Default : _list[index];

    // HSEngine.pas:1746
    internal void Put(int index, TItem item)
    {
        if (index < 0)
        {
            Error("List index out of bounds (%d)", value: index);
        }

        if (index >= _count)
        {
            SetCount(index + 1);
        }

        _list[index] = item;
    }

    // HSEngine.pas:1767
    internal void SetCapacity(int newCapacity)
    {
        if (newCapacity < _count || newCapacity > EngineServices.MaxListSize)
        {
            Error("List capacity out of bounds (%d)", value: newCapacity);
        }

        if (newCapacity != _capacity)
        {
            Array.Resize(ref _list, newSize: newCapacity);
            _capacity = newCapacity;
        }
    }

    // HSEngine.pas:1778
    internal void SetCount(int newCount)
    {
        if (newCount is < 0 or > EngineServices.MaxListSize)
        {
            Error("List count out of bounds (%d)", value: newCount);
        }

        if (newCount > _capacity)
        {
            SetCapacity(newCount);
        }

        if (newCount > _count)
        {
            _list.AsSpan(_count, length: newCount - _count).Fill(Default);
        }

        _count = newCount;
    }

    // HSEngine.pas:1681
    protected internal virtual void Grow()
    {
        int delta = _capacity > 64 ? _capacity / 4 : _capacity > 8 ? 16 : 4;
        SetCapacity(_capacity + delta);
    }

    // HSEngine.pas:1587
    public override void Dispose() => Clear();

    // HSEngine.pas:1592
    public override void Assign(Persistent? source)
    {
        if (source is DefaultItemList<TItem> list)
        {
            _count = list._count;
            SetCapacity(list._capacity);
            Array.Copy(list._list, sourceIndex: 0, destinationArray: _list, destinationIndex: 0, length: _count);
            Default = list.Default;
        }
        else
        {
            base.Assign(source);
        }
    }

    // HSEngine.pas:1606
    public int Add(TItem item)
    {
        int result = _count;
        if (result == _capacity)
        {
            Grow();
        }

        _list[result] = item;
        _count += 1;
        return result;
    }

    // HSEngine.pas:1625
    public void Clear()
    {
        SetCount(0);
        SetCapacity(0);
    }

    // HSEngine.pas:1631
    public void Delete(int index)
    {
        if (index < 0 || index >= _count)
        {
            Error("List index out of bounds (%d)", value: index);
        }

        _count -= 1;
        if (index < _count)
        {
            _list.AsSpan(index + 1, length: _count - index).CopyTo(_list.AsSpan(index, length: _count - index));
        }
    }

    // HSEngine.pas:1691
    public int IndexOf(TItem item)
    {
        int result = 0;
        while (result < _count && !_list[result].Equals(item))
        {
            result += 1;
        }

        return result == _count ? -1 : result;
    }

    public int Capacity { get => _capacity; set => SetCapacity(value); }
    public int Count { get => _count; set => SetCount(value); }

    // The item that new and out-of-range positions read.
    public TItem Default { get; set; }

    public TItem this[int index] { get => Get(index); set => Put(index, item: value); }

    public TItem[] List => _list;

    // HSEngine.pas:1640
    protected internal static void Error(string message, int value) => throw new ArgumentOutOfRangeException(paramName: null, message: DelphiFormat.Format(message, args: [value]));

    // The items from the first to the last in index order, read through the indexer. Each step
    // reads the count again, as the index loop over a live count does.
    public IEnumerator<TItem> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

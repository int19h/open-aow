namespace Aow.Rtl;

// CLASSES.PAS TList with a typed element. The algorithms are DelphiListCore.
public class DelphiList<T> : IDisposable, IReadOnlyList<T?> where T : class
{
    private T?[] _items = [];
    private int _count;

    public T?[] List => _items;

    public int Count
    {
        get => _count;
        // CLASSES.PAS TList.SetCount.
        set => DelphiListCore.SetCount(ref _items, ref _count, newCount: value);
    }

    public int Capacity
    {
        get => _items.Length;
        // CLASSES.PAS TList.SetCapacity.
        set => DelphiListCore.SetCapacity(ref _items, _count, newCapacity: value);
    }

    // CLASSES.PAS TList.Get and TList.Put.
    public T? this[int index]
    {
        get
        {
            DelphiListCore.Check(index, _count);
            return _items[index];
        }
        set
        {
            DelphiListCore.Check(index, _count);
            _items[index] = value;
        }
    }

    // CLASSES.PAS TList.Grow.
    protected virtual void Grow() => Capacity += DelphiListCore.Growth(Capacity);

    // CLASSES.PAS TList.Add.
    public int Add(T? item)
    {
        if (_count == Capacity)
        {
            Grow();
        }

        _items[_count] = item;
        return _count++;
    }

    // CLASSES.PAS TList.Insert.
    public void Insert(int index, T? item)
    {
        DelphiListCore.CheckInsert(index, _count);
        if (_count == Capacity)
        {
            Grow();
        }

        DelphiListCore.InsertAt(_items, ref _count, index, item);
    }

    // CLASSES.PAS TList.Delete leaves the spare slot intact.
    public void Delete(int index) => DelphiListCore.Delete(_items, ref _count, index);

    // CLASSES.PAS TList.IndexOf compares pointer identity, including IPointerBox aliases.
    public int IndexOf(T? item) => DelphiListCore.IndexOf(_items, _count, item);

    // CLASSES.PAS TList.Remove returns the index, or -1.
    public int Remove(T? item) => DelphiListCore.Remove(_items, ref _count, item);

    // CLASSES.PAS TList.Exchange.
    public void Exchange(int first, int second) => DelphiListCore.Exchange(_items, _count, first, second);

    // CLASSES.PAS TList.Move.
    public void Move(int current, int target)
    {
        if (current == target)
        {
            return;
        }

        DelphiListCore.Check(target, _count);
        T? item = this[current];
        Delete(current);
        Insert(target, item);
    }

    // CLASSES.PAS TList.First and TList.Last.
    public T? First() => this[0];
    public T? Last() => this[_count - 1];

    // CLASSES.PAS TList.Clear.
    public void Clear()
    {
        Count = 0;
        Capacity = 0;
    }

    // CLASSES.PAS TList.Pack.
    public void Pack() => DelphiListCore.Pack(_items, ref _count);

    // CLASSES.PAS TList.Expand.
    public DelphiList<T> Expand()
    {
        if (_count == Capacity)
        {
            Grow();
        }

        return this;
    }

    // CLASSES.PAS TList.Sort. Equal keys retain the Delphi swap order. The trace sees each sort
    // of a list of this element type, and its comparer, before it runs.
    public static Action<DelphiList<T>, Delegate>? TraceSort { get; set; }

    public void Sort(Comparison<T?> compare)
    {
        TraceSort?.Invoke(this, compare);
        DelphiListCore.Sort(_items, _count, compare);
    }

    // The same sort with a comparer of a type derived from T, for a list whose owner admits only
    // TItem. Each slot is a TItem or empty.
    public void Sort<TItem>(Comparison<TItem?> compare)
        where TItem : class, T
    {
        TraceSort?.Invoke(this, compare);
        DelphiListCore.SortAs(_items, _count, compare);
    }

    // Keeps the order of equal items. The address tie-breaks call this, and every other sort keeps the quicksort.
    public void SortStable(Comparison<T?> compare)
    {
        TraceSort?.Invoke(this, compare);
        DelphiListCore.SortStable(_items, _count, compare);
    }

    public void SortStable<TItem>(Comparison<TItem?> compare)
        where TItem : class, T
    {
        TraceSort?.Invoke(this, compare);
        DelphiListCore.SortStableAs(_items, _count, compare);
    }

    // CLASSES.PAS TList.Destroy.
    public virtual void Dispose() => Clear();

    // The items from the first to the last in index order, read through the indexer. Each step
    // reads the count again, as the index loop over a live count does.
    public IEnumerator<T?> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

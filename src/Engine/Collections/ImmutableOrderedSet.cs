using System.Collections;
using Aow.Rtl;

namespace Aow.Engine.Collections;

/// <summary>
/// An immutable set with the order and membership of <see cref="OrderedSet{T, TKey}"/>.
/// <see cref="Empty"/> is the one empty instance of a closed element and key.
/// Add and Remove return a new instance when the contents change, and the same instance when they do not.
/// A field that holds this set is initialized to <see cref="Empty"/>, because an unset field is null.
/// Contains is a binary search, logarithmic in the count.
/// Add and Remove copy the array, linear in the count.
/// Enumeration walks the array in key order, linear in the count. The array never changes, so an
/// enumeration never meets a change. A <c>foreach</c> over this type allocates nothing.
/// Two sets are equal when they hold equal keys. The elements are not compared, so sets from two
/// catalogs with the same keys are equal. There is no indexer: an index loop over a property that
/// holds the set reads a new set after each change and then skips an element.
/// </summary>
/// <typeparam name="T">The element. It declares its order through <see cref="IStableOrdered{TKey}"/>.</typeparam>
/// <typeparam name="TKey">
/// The stored key. It is a total order, and keys that compare equal have the same hash.
/// </typeparam>
public sealed class ImmutableOrderedSet<T, [HashKey] TKey> : IReadOnlySet<T>, IEquatable<ImmutableOrderedSet<T, TKey>>
    where T : IStableOrdered<TKey>
    where TKey : IComparable<TKey>
{
    /// <summary>The empty set. Every empty result of this closed type is this instance.</summary>
    public static ImmutableOrderedSet<T, TKey> Empty { get; } = new([]);

    private readonly StoredEntry<T, TKey>[] _entries;

    private ImmutableOrderedSet(StoredEntry<T, TKey>[] entries) => _entries = entries;

    /// <summary>
    /// The set of <paramref name="items"/>, in any order. It sorts once, so it is the way to build a set of many elements.
    /// Two elements whose keys compare equal are refused.
    /// </summary>
    public static ImmutableOrderedSet<T, TKey> CreateRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        List<StoredEntry<T, TKey>> read = [];
        foreach (T item in items)
        {
            read.Add(new StoredEntry<T, TKey>(StableKeyOrder.ReadKey<T, TKey>(item), element: item));
        }

        if (read.Count == 0)
        {
            return Empty;
        }

        StoredEntry<T, TKey>[] entries = [.. read];
        Array.Sort(entries, comparison: static (left, right) => left.Key.CompareTo(right.Key));
        for (int i = 1; i < entries.Length; i++)
        {
            if (entries[i - 1].Key.CompareTo(entries[i].Key) == 0)
            {
                throw new ArgumentException(message: $"Two elements have the key {entries[i].Key}.", paramName: nameof(items));
            }
        }

        return new ImmutableOrderedSet<T, TKey>(entries);
    }

    /// <summary>The number of elements.</summary>
    public int Count => _entries.Length;

    /// <summary>The elements from the highest key to the lowest. A <c>foreach</c> over it allocates nothing.</summary>
    public ReverseSequence Reversed => new(_entries);

    /// <summary>
    /// Returns a set that also contains <paramref name="item"/> when its key is new.
    /// The stored element stays when the keys compare equal, and this instance is returned.
    /// </summary>
    public ImmutableOrderedSet<T, TKey> Add(T item)
    {
        TKey key = StableKeyOrder.ReadKey<T, TKey>(item);
        int index = Find(key);
        return index >= 0 ? this : InsertAt(index: ~index, entry: new StoredEntry<T, TKey>(key, element: item));
    }

    /// <summary>
    /// Returns a set without the element whose stored key compares equal to the probe key read now.
    /// Returns this instance when the key is absent, and <see cref="Empty"/> when the last element leaves.
    /// </summary>
    public ImmutableOrderedSet<T, TKey> Remove(T item) => RemoveKey(StableKeyOrder.ReadKey<T, TKey>(item));

    /// <summary>
    /// Returns a set without the element whose stored key compares equal to <paramref name="key"/>.
    /// Returns this instance when the key is absent, and <see cref="Empty"/> when the last element leaves.
    /// </summary>
    public ImmutableOrderedSet<T, TKey> RemoveKey(TKey key)
    {
        int index = Find(key);
        return index < 0 ? this : RemoveAt(index);
    }

    /// <summary>
    /// The elements of both sets. Where the keys compare equal, the element of this set stays.
    /// Returns this instance when <paramref name="other"/> brings no new key, and <paramref name="other"/>
    /// when this set is empty.
    /// </summary>
    public ImmutableOrderedSet<T, TKey> Union(ImmutableOrderedSet<T, TKey> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (_entries.Length == 0)
        {
            return other;
        }

        int newCount = 0;
        foreach (StoredEntry<T, TKey> entry in other._entries)
        {
            if (Find(entry.Key) < 0)
            {
                newCount++;
            }
        }

        if (newCount == 0)
        {
            return this;
        }

        // Both arrays are in key order, so one pass over both gives the merged order.
        StoredEntry<T, TKey>[] entries = new StoredEntry<T, TKey>[_entries.Length + newCount];
        int ownIndex = 0;
        int otherIndex = 0;
        for (int i = 0; i < entries.Length; i++)
        {
            int comparison = ownIndex == _entries.Length ? 1
                : otherIndex == other._entries.Length ? -1
                : _entries[ownIndex].Key.CompareTo(other._entries[otherIndex].Key);
            entries[i] = comparison <= 0 ? _entries[ownIndex] : other._entries[otherIndex];
            if (comparison <= 0)
            {
                ownIndex++;
            }

            if (comparison >= 0)
            {
                otherIndex++;
            }
        }

        return new ImmutableOrderedSet<T, TKey>(entries);
    }

    /// <summary>
    /// The elements for which <paramref name="predicate"/> holds. It is asked once for each element, in key order.
    /// Returns this instance when every element stays, and <see cref="Empty"/> when none does.
    /// </summary>
    public ImmutableOrderedSet<T, TKey> Where(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        StoredEntry<T, TKey>[]? kept = null;
        int keptCount = 0;
        for (int i = 0; i < _entries.Length; i++)
        {
            if (predicate(_entries[i].Element))
            {
                kept?[keptCount] = _entries[i];
                keptCount++;
            }
            else if (kept is null)
            {
                // The first element that leaves. Everything before it stays.
                kept = new StoredEntry<T, TKey>[_entries.Length - 1];
                Array.Copy(_entries, destinationArray: kept, length: i);
            }
        }

        if (kept is null)
        {
            return this;
        }

        if (keptCount == 0)
        {
            return Empty;
        }

        Array.Resize(ref kept, newSize: keptCount);
        return new ImmutableOrderedSet<T, TKey>(kept);
    }

    /// <summary>True when a stored key compares equal to the probe key read now.</summary>
    public bool Contains(T item) => Find(StableKeyOrder.ReadKey<T, TKey>(item)) >= 0;

    /// <summary>True when a stored key compares equal to <paramref name="key"/>. No element is read.</summary>
    public bool ContainsKey(TKey key) => Find(key) >= 0;

    /// <summary>The element whose stored key compares equal to <paramref name="key"/>, or the default of the element type.</summary>
    public T? GetValueOrDefault(TKey key)
    {
        int index = Find(key);
        return index < 0 ? default : _entries[index].Element;
    }

    /// <summary>The element with the highest key, or the default of the element type in an empty set.</summary>
    public T? LastOrDefault() => _entries.Length == 0 ? default : _entries[^1].Element;

    /// <summary>True when both sets hold the same keys. The elements are not compared.</summary>
    public bool Equals(ImmutableOrderedSet<T, TKey>? other)
    {
        if (ReferenceEquals(this, objB: other))
        {
            return true;
        }

        if (other is null || other._entries.Length != _entries.Length)
        {
            return false;
        }

        for (int i = 0; i < _entries.Length; i++)
        {
            if (_entries[i].Key.CompareTo(other._entries[i].Key) != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True for a set of the same type that holds the same keys.</summary>
    public override bool Equals(object? obj) => Equals(obj as ImmutableOrderedSet<T, TKey>);

    /// <summary>FNV-1a 32-bit over the hashes of the keys in key order. It is the same in every process when the hash of a key is.</summary>
    public override int GetHashCode()
    {
        const uint offsetBasis = 2_166_136_261;
        const uint prime = 16_777_619;
        uint hash = offsetBasis;
        foreach (StoredEntry<T, TKey> entry in _entries)
        {
            hash = unchecked((hash ^ (uint)entry.Key.GetHashCode()) * prime);
        }

        return unchecked((int)hash);
    }

    /// <summary>True when every stored key compares equal to some probe key.</summary>
    public bool IsSubsetOf(IEnumerable<T> other) => Stored().IsSubsetOf(other);

    /// <summary>True when every stored key compares equal to some probe key and a probe key is new.</summary>
    public bool IsProperSubsetOf(IEnumerable<T> other) => Stored().IsProperSubsetOf(other);

    /// <summary>True when every probe key compares equal to a stored key.</summary>
    public bool IsSupersetOf(IEnumerable<T> other) => Stored().IsSupersetOf(other);

    /// <summary>True when every probe key compares equal to a stored key and a stored key is absent from the probes.</summary>
    public bool IsProperSupersetOf(IEnumerable<T> other) => Stored().IsProperSupersetOf(other);

    /// <summary>True when some stored key compares equal to a probe key.</summary>
    public bool Overlaps(IEnumerable<T> other) => Stored().Overlaps(other);

    /// <summary>True when the stored keys and the probe keys are the same keys.</summary>
    public bool SetEquals(IEnumerable<T> other) => Stored().SetEquals(other);

    /// <summary>The elements in stored-key order.</summary>
    public Enumerator GetEnumerator() => new(_entries, isReversed: false);

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // A mutable set over the same stored keys and elements. A changed element key cannot move it.
    private OrderedSet<T, TKey> Stored() => OrderedSet<T, TKey>.FromSorted(_entries);

    private int Find(TKey key) => StableKeyOrder.Find(_entries, probe: key);

    private ImmutableOrderedSet<T, TKey> InsertAt(int index, StoredEntry<T, TKey> entry)
    {
        StoredEntry<T, TKey>[] entries = new StoredEntry<T, TKey>[_entries.Length + 1];
        Array.Copy(_entries, destinationArray: entries, length: index);
        entries[index] = entry;
        Array.Copy(_entries, sourceIndex: index, destinationArray: entries, destinationIndex: index + 1, length: _entries.Length - index);
        return new ImmutableOrderedSet<T, TKey>(entries);
    }

    private ImmutableOrderedSet<T, TKey> RemoveAt(int index)
    {
        if (_entries.Length == 1)
        {
            return Empty;
        }

        StoredEntry<T, TKey>[] entries = new StoredEntry<T, TKey>[_entries.Length - 1];
        Array.Copy(_entries, destinationArray: entries, length: index);
        Array.Copy(_entries, sourceIndex: index + 1, destinationArray: entries, destinationIndex: index, length: _entries.Length - index - 1);
        return new ImmutableOrderedSet<T, TKey>(entries);
    }

    /// <summary>A walk over the elements of one set, up or down. A change of the owner of the set does not reach it.</summary>
    public struct Enumerator : IEnumerator<T>
    {
        private readonly StoredEntry<T, TKey>[] _entries;
        private readonly bool _isReversed;
        private int _index;

        internal Enumerator(StoredEntry<T, TKey>[] entries, bool isReversed)
        {
            _entries = entries;
            _isReversed = isReversed;
            Reset();
        }

        public readonly T Current => _entries[_index].Element;

        readonly object? IEnumerator.Current => Current;

        public bool MoveNext()
        {
            int next = _isReversed ? _index - 1 : _index + 1;
            if ((uint)next >= (uint)_entries.Length)
            {
                // Current has no element from here on, and a further call gives the same answer.
                _index = _isReversed ? -1 : _entries.Length;
                return false;
            }

            _index = next;
            return true;
        }

        public void Reset() => _index = _isReversed ? _entries.Length : -1;

        public readonly void Dispose()
        {
        }

        // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
        public override readonly bool Equals(object? obj)
            => throw new NotSupportedException("Enumerator does not support value equality or identity hashing (issue 417).");

        public override readonly int GetHashCode()
            => throw new NotSupportedException("Enumerator does not support identity hashing on the game thread (issue 417).");
    }

    /// <summary>The elements of one set from the highest key to the lowest.</summary>
    public readonly struct ReverseSequence
    {
        private readonly StoredEntry<T, TKey>[] _entries;

        internal ReverseSequence(StoredEntry<T, TKey>[] entries) => _entries = entries;

        public Enumerator GetEnumerator() => new(_entries, isReversed: true);

        // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
        public override bool Equals(object? obj)
            => throw new NotSupportedException("ReverseSequence does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("ReverseSequence does not support identity hashing on the game thread (issue 417).");
    }
}

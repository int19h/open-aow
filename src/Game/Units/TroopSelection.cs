using System.Collections;
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

/// <summary>
/// Troops in the order of their army or target list. <see cref="All(Army)"/> is a live view of that
/// army, so it includes later joins. <see cref="Of(IReadOnlyList{Troop}, IEnumerable{Troop})"/> is
/// a snapshot. For example, All(army) follows an army after a join, and Of(army.Units, [firstTroop])
/// keeps only firstTroop.
/// </summary>
public readonly struct TroopSelection : IReadOnlyList<Troop>
{
    private readonly IReadOnlyList<Troop>? _order;
    private readonly IReadOnlyList<Troop>? _units;

    private TroopSelection(IReadOnlyList<Troop> units, bool isLiveAll)
    {
        _order = units;
        _units = units;
        IsLiveAll = isLiveAll;
    }

    private TroopSelection(IReadOnlyList<Troop> order, IReadOnlyList<Troop> selected)
    {
        _order = order;
        _units = selected;
    }

    internal IReadOnlyList<Troop> Order => _order ?? [];

    public int Count => _units?.Count ?? 0;

    public bool IsEmpty => Count == 0;

    internal bool IsLiveAll { get; }

    public Troop this[int index] => _units is null ? throw new ArgumentOutOfRangeException(nameof(index)) : _units[index];

    public static TroopSelection All(Army army) => new(army.Units, isLiveAll: true);

    public static TroopSelection All(IReadOnlyList<Troop> units) => new(units, isLiveAll: true);

    public static TroopSelection Of(IReadOnlyList<Troop> order, IEnumerable<Troop> selected)
    {
        List<Troop> candidates = [.. selected];
        List<Troop> ordered = [];
        foreach (Troop troop in order)
        {
            if (ContainsReference(candidates, sought: troop) && !ContainsReference(ordered, sought: troop))
            {
                ordered.Add(troop);
            }
        }

        return new TroopSelection(order, selected: ordered.ToArray());
    }

    public static TroopSelection Of(IReadOnlyList<Troop> units) => Of(units, selected: units);

    public bool Contains(Troop troop)
    {
        for (int i = 0; i < Count; i++)
        {
            if (ReferenceEquals(this[i], troop))
            {
                return true;
            }
        }

        return false;
    }

    public bool SameUnits(TroopSelection other)
    {
        if (Count != other.Count)
        {
            return false;
        }

        for (int i = 0; i < Count; i++)
        {
            if (!other.Contains(this[i]))
            {
                return false;
            }
        }

        return true;
    }

    public bool IsAllOf(Army army) => SameUnits(All(army));

    public TroopSelection Where(Func<Troop, bool> predicate)
    {
        List<Troop> selected = [];
        for (int i = 0; i < Count; i++)
        {
            Troop troop = this[i];
            if (predicate(troop))
            {
                selected.Add(troop);
            }
        }

        return Of(_order ?? [], selected: selected);
    }

    public TroopSelection Except(Troop troop)
    {
        List<Troop> selected = [];
        for (int i = 0; i < Count; i++)
        {
            Troop candidate = this[i];
            if (!ReferenceEquals(candidate, troop))
            {
                selected.Add(candidate);
            }
        }

        return Of(_order ?? [], selected: selected);
    }

    public TroopSelection Except(TroopSelection other)
    {
        List<Troop> selected = [];
        for (int i = 0; i < Count; i++)
        {
            Troop candidate = this[i];
            if (!other.Contains(candidate))
            {
                selected.Add(candidate);
            }
        }

        return Of(_order ?? [], selected: selected);
    }

    public TroopSelection Including(Troop troop)
    {
        List<Troop> selected = [.. this];
        if (!Contains(troop))
        {
            selected.Add(troop);
        }

        return _order is null ? new TroopSelection([troop], isLiveAll: false) : Of(_order, selected: selected);
    }

    public Enumerator GetEnumerator() => new(_units);

    IEnumerator<Troop> IEnumerable<Troop>.GetEnumerator() => new Enumerator(_units);

    IEnumerator IEnumerable.GetEnumerator() => new Enumerator(_units);

    private static bool ContainsReference(IReadOnlyList<Troop> units, Troop sought)
    {
        for (int i = 0; i < units.Count; i++)
        {
            if (ReferenceEquals(units[i], sought))
            {
                return true;
            }
        }

        return false;
    }

    public struct Enumerator(IReadOnlyList<Troop>? units) : IEnumerator<Troop>
    {
        private int _index = -1;

        public readonly Troop Current => _index >= 0 && _index < (units?.Count ?? 0) ? units![_index] : throw new InvalidOperationException();

        readonly object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            _index++;
            return _index < (units?.Count ?? 0);
        }

        public void Reset() => _index = -1;

        public readonly void Dispose()
        {
        }
    }
}

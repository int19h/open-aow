// Translated from AoWE.pas.
using System.Collections;
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Combat;

public class CombatPredictorUnitList : IEnumerable<CombatPredictorUnit>
{
    private readonly List<CombatPredictorUnit> _items = [];

    public int Count => _items.Count;

    public CombatPredictorUnit this[int index] => _items[index];

    public void Add(CombatPredictorUnit unit) => _items.Add(unit);

    public void RemoveAt(int index) => _items.RemoveAt(index);

    public void Clear() => _items.Clear();

    public IEnumerator<CombatPredictorUnit> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public int IndexOf(CombatPredictorUnit unit) => _items.IndexOf(unit);

    public int IndexOfUnit(Troop? troop) => _items.FindLastIndex(unit => unit.Troop == troop);

    public int IndexOfCpuId(int cpuId) => _items.FindLastIndex(unit => unit.CpuId == cpuId);

    public int FindLastIndex(Predicate<CombatPredictorUnit> match) => _items.FindLastIndex(match);
}

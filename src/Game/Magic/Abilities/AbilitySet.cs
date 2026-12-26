using System.Collections;
using Aow.Engine.Collections;

namespace Aow.Game.Magic.Abilities;

/// <summary>
/// An immutable set of abilities in the order of the catalog, which is the order of the walks of the
/// original: ascending ids. It is an <see cref="ImmutableOrderedSet{T, TKey}"/> with a filter in front.
/// A rule that names an ability asks by its id. An id that no element has is an answer and no error:
/// a unit has no ability of a mod that is not loaded, and none with the id of "no ability".
/// </summary>
public sealed class AbilitySet : IReadOnlyCollection<Ability>, IEquatable<AbilitySet>
{
    /// <summary>The empty set. Every empty result is this instance.</summary>
    public static AbilitySet Empty { get; } = new(ImmutableOrderedSet<Ability, CatalogPosition>.Empty);

    private readonly ImmutableOrderedSet<Ability, CatalogPosition> _abilities;

    // One bit for the place of each ability, folded to 64. A clear bit proves that an ability is absent.
    // The rules of moves, protection and immunity ask millions of times in a turn for abilities that a
    // unit does not have, and this answer costs no search.
    private readonly ulong _filter;

    private AbilitySet(ImmutableOrderedSet<Ability, CatalogPosition> abilities)
    {
        _abilities = abilities;
        foreach (Ability ability in abilities)
        {
            _filter |= FilterBit(ability.CatalogPosition);
        }
    }

    /// <summary>The set of <paramref name="abilities"/>, in any order. Two abilities with the same place are refused.</summary>
    public static AbilitySet CreateRange(IEnumerable<Ability> abilities)
    {
        ImmutableOrderedSet<Ability, CatalogPosition> set = ImmutableOrderedSet<Ability, CatalogPosition>.CreateRange(abilities);
        return set.Count == 0 ? Empty : new AbilitySet(set);
    }

    public int Count => _abilities.Count;

    /// <summary>The abilities from the last place to the first. A <c>foreach</c> over it allocates nothing.</summary>
    public ImmutableOrderedSet<Ability, CatalogPosition>.ReverseSequence Reversed => _abilities.Reversed;

    /// <summary>The set with the ability, or this set when it holds one with the same place.</summary>
    public AbilitySet Add(Ability ability) => With(_abilities.Add(ability));

    /// <summary>The set without the ability, or this set when it does not hold it.</summary>
    public AbilitySet Remove(Ability ability) => With(_abilities.Remove(ability));

    /// <summary>The set without the ability with this id, or this set when it does not hold it.</summary>
    public AbilitySet Remove(AbilityId abilityId) => With(_abilities.RemoveKey(PlaceOf(abilityId)));

    /// <summary>The abilities of both sets, or one of the two sets when the other brings nothing new.</summary>
    public AbilitySet Union(AbilitySet other) => Count == 0 ? other : With(_abilities.Union(other._abilities));

    /// <summary>The abilities that <paramref name="predicate"/> accepts, or this set when it accepts all.</summary>
    public AbilitySet Where(Func<Ability, bool> predicate) => With(_abilities.Where(predicate));

    public bool Contains(Ability ability) => Contains(ability.CatalogPosition);

    /// <summary>True when the set holds the ability with this id.</summary>
    public bool Contains(AbilityId abilityId) => Contains(PlaceOf(abilityId));

    /// <summary>The ability with this id, or null when the set does not hold it.</summary>
    public Ability? Find(AbilityId abilityId)
    {
        CatalogPosition place = PlaceOf(abilityId);
        return (_filter & FilterBit(place)) == 0 ? null : _abilities.GetValueOrDefault(place);
    }

    public ImmutableOrderedSet<Ability, CatalogPosition>.Enumerator GetEnumerator() => _abilities.GetEnumerator();

    IEnumerator<Ability> IEnumerable<Ability>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Two sets are equal when their abilities have the same places.</summary>
    public bool Equals(AbilitySet? other) => other is not null && _abilities.Equals(other._abilities);

    public override bool Equals(object? obj) => Equals(obj as AbilitySet);

    public override int GetHashCode() => _abilities.GetHashCode();

    private bool Contains(CatalogPosition place) => (_filter & FilterBit(place)) != 0 && _abilities.ContainsKey(place);

    private AbilitySet With(ImmutableOrderedSet<Ability, CatalogPosition> abilities)
        => ReferenceEquals(abilities, _abilities) ? this : abilities.Count == 0 ? Empty : new AbilitySet(abilities);

    private static CatalogPosition PlaceOf(AbilityId abilityId) => new(abilityId.Value);

    // A shift takes the low six bits of its count.
    private static ulong FilterBit(CatalogPosition place) => 1UL << place.Slot;
}

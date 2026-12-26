using Aow.Game.Magic.Abilities;

namespace Aow.Game.Tests;

/// <summary>
/// A set of abilities walks in the order of the catalog, and an id that no element has is an answer.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class AbilitySetTests : IDisposable
{
    // The fixture registers a part of the abilities. These objects stand outside the registry.
    private readonly List<Ability> _created = [];

    public void Dispose()
    {
        foreach (Ability ability in _created)
        {
            ability.Dispose();
        }
    }

    [Fact]
    public void TheWalkIsTheCatalogOrderAndNotTheNameOrder()
    {
        Ability[] catalog = AllAbilities();
        Assert.Equal(147, catalog.Length);

        // From the last to the first and by steps of five (147 is no multiple of five), so no caller hands the order over.
        AbilitySet backwards = AbilitySet.CreateRange(catalog.Reverse());
        AbilitySet mixed = AbilitySet.Empty;
        for (int i = 0; i < catalog.Length; i++)
        {
            mixed = mixed.Add(catalog[i * 5 % catalog.Length]);
        }

        Assert.Equal(catalog.Length, mixed.Count);
        Assert.Equal(catalog.Select(static ability => ability.AbilityId), backwards.Select(static ability => ability.AbilityId));
        Assert.Equal(catalog.Select(static ability => ability.AbilityId), mixed.Select(static ability => ability.AbilityId));
        Ability[] reversed = [.. mixed.Reversed];
        Assert.Equal(catalog.Reverse().Select(static ability => ability.AbilityId), reversed.Select(static ability => ability.AbilityId));
        Assert.True(backwards.Equals(mixed));
        Assert.Equal(backwards.GetHashCode(), actual: mixed.GetHashCode());

        List<string> names = [.. catalog.Select(static ability => ability.StableKey.Name)];
        List<string> sorted = [.. names];
        sorted.Sort(StringComparer.Ordinal);
        Assert.NotEqual(names, sorted);
    }

    // Equals of an ability compares its catalog name, and the set compares its place. Inside one catalog both agree.
    [Fact]
    public void ThePlaceAndTheNameGiveTheSameIdentity()
    {
        Ability[] catalog = AllAbilities();
        Ability[] again = AllAbilities();
        for (int i = 0; i < catalog.Length; i++)
        {
            Assert.Equal(catalog[i].AbilityId.Value, catalog[i].CatalogPosition.Slot);
            for (int j = 0; j < again.Length; j++)
            {
                Assert.Equal(catalog[i].Equals(again[j]), actual: catalog[i].CatalogPosition == again[j].CatalogPosition);
            }
        }
    }

    [Fact]
    public void AnIdThatNoElementHasIsAnAnswer()
    {
        AbilitySet set = AbilitySet.Empty.Add(Create(AbilityId.Strike)).Add(Create(AbilityId.Walking));
        Assert.True(set.Contains(AbilityId.Strike));
        Assert.Equal(AbilityId.Walking, set.Find(AbilityId.Walking)?.AbilityId);

        // No ability, a free slot of the base game, an ability of a mod that is not loaded, and one that this set does not hold.
        foreach (int number in (int[])[AbilityId.NoneValue, 33, 170, int.MaxValue, AbilityId.Flying.Value])
        {
            AbilityId abilityId = AbilityId.FromInt32(number);
            Assert.False(set.Contains(abilityId));
            Assert.Null(set.Find(abilityId));
            Assert.Same(set, set.Remove(abilityId));
            Assert.False(AbilitySet.Empty.Contains(abilityId));
        }

        Assert.Equal([AbilityId.Strike], set.Remove(AbilityId.Walking).Select(static ability => ability.AbilityId));
    }

    // The filter of the set folds the places to 64, so these three abilities share one. The search still tells them apart.
    [Fact]
    public void AbilitiesWithTheSamePlaceInTheFilterAreDifferent()
    {
        AbilitySet set = AbilitySet.Empty.Add(Create(AbilityId.FromInt32(1))).Add(Create(AbilityId.FromInt32(129)));
        Assert.True(set.Contains(AbilityId.FromInt32(1)));
        Assert.False(set.Contains(AbilityId.FromInt32(65)));
        Assert.Null(set.Find(AbilityId.FromInt32(65)));
        Assert.Same(set, set.Remove(AbilityId.FromInt32(65)));
        Assert.Equal([1, 65, 129], set.Add(Create(AbilityId.FromInt32(65))).Select(static ability => ability.AbilityId.Value));
        AbilitySet smaller = set.Remove(AbilityId.FromInt32(1));
        Assert.False(smaller.Contains(AbilityId.FromInt32(1)));
        Assert.True(smaller.Contains(AbilityId.FromInt32(129)));
    }

    // The set asks for the place only. An ability of a mod has no name in the table of the base game.
    [Fact]
    public void AnAbilityBehindTheBaseGameWalksLast()
    {
        Ability added = Create(AbilityId.FromInt32(170));
        AbilitySet set = AbilitySet.CreateRange([added, .. AllAbilities()]);
        Assert.Same(added, set.LastOrDefault());
        Assert.Same(added, set.Find(AbilityId.FromInt32(170)));
        Assert.Equal(147, set.Remove(added.AbilityId).Count);
    }

    [Fact]
    public void AChangeLeavesTheOldSetAsItWas()
    {
        AbilitySet twenty = AbilitySet.CreateRange(AllAbilities().Take(20));
        Ability second = Create(AbilityId.Walking);

        // The unit has the ability already: the first object stays and nothing is made.
        Assert.Same(twenty, twenty.Add(second));
        Assert.NotSame(second, twenty.Find(AbilityId.Walking));

        AbilitySet more = twenty.Add(Create(AbilityId.Dominate));
        AbilitySet less = twenty.Remove(AbilityId.Walking);
        Assert.Equal(21, more.Count);
        Assert.Equal(19, less.Count);
        Assert.Equal(20, twenty.Count);
        Assert.True(twenty.Contains(AbilityId.Walking));
        Assert.False(twenty.Contains(AbilityId.Dominate));
        Assert.True(twenty.Equals(more.Remove(AbilityId.Dominate)));
        Assert.True(twenty.Equals(less.Add(second)));
    }

    // The count of the original never shrinks (SetAbSet in Ability.PAS), and the stored count here follows the set
    // (deviations.md, section 281).
    [Fact]
    public void TheStoredCountEndsAtTheLastAbility()
    {
        using AbilityOwner owner = new(null) { Holder = EngineFixture.Engine };
        using AbilityOwner source = new(null) { Holder = EngineFixture.Engine };
        source.AddOwnAbility(Create(AbilityId.Walking));

        owner.AddOwnAbility(Create(AbilityId.Mountaineering));
        owner.AddOwnAbility(Create(AbilityId.Walking));
        Assert.Equal(AbilityId.Mountaineering.Value + 1, OriginalAbilityBits.CountFor(owner.OwnAbilities));
        owner.RemoveOwnAbility(AbilityId.Mountaineering);
        Assert.Equal(1, OriginalAbilityBits.CountFor(owner.OwnAbilities));

        // The original raises its count for an ability that is not there.
        owner.RemoveOwnAbility(AbilityId.Dominate);
        Assert.Equal(1, OriginalAbilityBits.CountFor(owner.OwnAbilities));

        owner.AssignAbility(source);
        Assert.Same(source.OwnAbilities, owner.OwnAbilities);

        owner.ClearOwnAbilities();
        Assert.Equal(0, OriginalAbilityBits.CountFor(owner.OwnAbilities));
        _ = Assert.Single(source.OwnAbilities);
    }

    private Ability[] AllAbilities()
        => [.. Enumerable.Range(start: 0, count: 170).Where(static number => AbilityId.ToName(number) is not null).Select(number => Create(AbilityId.FromInt32(number)))];

    private Ability Create(AbilityId abilityId)
    {
        Ability ability = new(null, holder: EngineFixture.Engine, abilityId: abilityId);
        _created.Add(ability);
        return ability;
    }
}

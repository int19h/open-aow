using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class UnitSelectorTests
{
    private sealed class WoundedHero : Hero
    {
        private readonly sbyte _hits;
        private readonly sbyte _hitPoints;

        internal WoundedHero(int id, sbyte hits, sbyte hitPoints) : base(null)
        {
            UnitId = id;
            _hits = hits;
            _hitPoints = hitPoints;
        }

        public override int UnitGraphicsResourceIndex => 0;

        public override int Hits => _hits;

        public override int GetHitPoints() => _hitPoints;
    }

    // Ability.PAS 686 hard-casts every listed unit to TUnit, and a hero passes through that cast to
    // the virtual calls. Healing a stack that holds a hero once crashed with an invalid cast here.
    [Fact]
    public void HealingSetupAcceptsHeroesAndSelectsOnlyTheWounded()
    {
        EngineFixture.SetPack(null);
        UnitUserList units = new(null) { Holder = EngineFixture.Engine };
        HealingUnitSelector selector = new(EngineFixture.Engine);
        try
        {
            _ = units.AddUnit(new WoundedHero(1, hits: 10, hitPoints: 10));
            _ = units.AddUnit(new WoundedHero(2, hits: 4, hitPoints: 10));
            selector.Setup(null, units.Units);
            // The sort puts the higher unit id first, so the wounded hero is item 0.
            Assert.Equal(2, selector.Units[0].UnitId);
            Assert.Equal(2, selector.SelectableUnits[0].UnitId);
        }
        finally
        {
            selector.Units.Clear();
            units.Clear();
        }
    }

    [Fact]
    public void ASecondSetupDropsTheUnitsAcceptedByTheFirst()
    {
        EngineFixture.SetPack(null);
        UnitUserList first = new(null) { Holder = EngineFixture.Engine };
        UnitUserList second = new(null) { Holder = EngineFixture.Engine };
        HealingUnitSelector selector = new(EngineFixture.Engine);
        try
        {
            _ = first.AddUnit(new WoundedHero(1, hits: 4, hitPoints: 10));
            selector.Setup(null, first.Units);
            selector.SelectedUnits = selector.SelectableUnits;
            _ = Assert.Single(selector.SelectedUnits);
            selector.Setup(null, first.Units);
            Assert.Empty(selector.SelectedUnits);

            selector.SelectedUnits = selector.SelectableUnits;
            _ = second.AddUnit(new WoundedHero(2, hits: 10, hitPoints: 10));
            selector.Setup(null, second.Units);
            Assert.Empty(selector.SelectableUnits);
            Assert.Empty(selector.SelectedUnits);
        }
        finally
        {
            selector.Units.Clear();
            first.Clear();
            second.Clear();
        }
    }
}

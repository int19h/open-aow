using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

// Issue 330. Each fact holds an absence whose old number compared differently from null.
[Collection("Engine")]
[EngineState]
public sealed class ScreensNothingTests
{
    [Fact]
    public void AStoneWallHasNoFortifyPriceAndTheOrderRefuses()
    {
        City city = new(null, holder: EngineFixture.Engine) { WallType = 2 };
        Assert.Null(city.FortifyCost());
        Assert.False(new Fortify().CanExecute(city.Production).IsAllowed);
    }

    [Fact]
    public void ARaceTheCityAlreadyIsHasNoMigrationTime()
    {
        City city = new(null, holder: EngineFixture.Engine);
        Assert.Null(city.MigrationTime(city.Race));
    }

    [Fact]
    public void AHeroHasNoTrainingPrice()
    {
        Arena arena = new(null) { Holder = EngineFixture.Engine };
        Hero hero = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(arena.UnitTrainCost(hero));
    }

    [Fact]
    public void ATowerWithoutASpellHasNoPrice()
    {
        WizardsTower tower = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(tower.BuyCost());
    }

    [Fact]
    public void AMissingEnchantmentHasNoDispelMana()
    {
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        using (EngineFixture.UseMap(map))
        {
            DisjunctionSpellCaster caster = new(null) { Holder = EngineFixture.Engine };
            Assert.Null(caster.GetMana());
        }

        map.Dispose();
    }

    [Fact]
    public void AnEmptyArmyHasNoTransporterAndTheFirstSlotStillCounts()
    {
        Army army = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(army.IndexOfTransporter(255));
        Carrier carrier = new(null) { Holder = EngineFixture.Engine };
        Assert.NotEqual(-1, army.AddChild(carrier));
        Assert.Equal(0, army.IndexOfTransporter(255));
    }

    [Fact]
    public void AStoredDayOfZeroIsSeenAndAStoredGapIsNot()
    {
        Player player = new(null) { Holder = EngineFixture.Engine, PlayerIndex = PlayerId.Player2 };
        player.FirstDaySeen.Add(0);
        player.FirstDaySeen.Add(player.FirstDaySeenDefault);
        Assert.Equal(0, player.GetFirstDaySeen(PlayerId.FromOriginal(0)));
        Assert.Null(player.GetFirstDaySeen(PlayerId.Player1));
        Assert.Equal(0, player.GetFirstDaySeen(player.PlayerIndex));
    }

    [Fact]
    public void ANegativeScenarioIdIsNoScenarioAndZeroStaysZero()
    {
        Campaign campaign = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(campaign.CurrentScenarioId);
        Assert.Null(campaign.NextScenarioId);
        campaign.CurrentScenarioId = -1;
        Assert.Null(campaign.CurrentScenarioId);
        campaign.CurrentScenarioId = 0;
        Assert.Equal(0, campaign.CurrentScenarioId);
        campaign.SelectNextScenario(-1);
        Assert.Null(campaign.NextScenarioId);
        campaign.SelectNextScenario(4);
        Assert.Equal(4, campaign.NextScenarioId);
    }

    [Fact]
    public void ANegativePathIsNoneAndPathZeroStays()
    {
        WorldMapCampaignScenario scenario = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(scenario.GetPath(0));
        scenario.SetPath(0, value: 0);
        Assert.Equal(0, scenario.GetPath(0));
        scenario.SetPath(1, value: null);
        Assert.Null(scenario.GetPath(1));
    }

    [Fact]
    public void AnyRaceIsNullAndRaceZeroStays()
    {
        RemotePlayer player = new(null) { Holder = EngineFixture.Engine };
        Assert.Equal(0, player.PreferredRace);
        player.PreferredRace = 255;
        Assert.Null(player.PreferredRace);
        player.PreferredRace = -1;
        Assert.Null(player.PreferredRace);
        player.PreferredRace = 3;
        Assert.Equal(3, player.PreferredRace);
    }

    [Fact]
    public void AnEntryWithoutSideIconsHasNone()
    {
        EventLog log = new(null, holder: EngineFixture.Engine);
        Assert.Null(log.MiddleIcon);
        Assert.Null(log.RightIcon);
    }

    [Fact]
    public void ASpriteThatIsNotMovingHasNoStep()
    {
        UnitHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(sprite.MoveStep);
        Assert.False(sprite.Moving());
        Assert.Null(sprite.GetMoveStatus());
        Assert.Null(sprite.MoveNext());
        sprite.MoveStep = 0;
        Assert.True(sprite.Moving());
        sprite.SetMoveStatus(-1);
        Assert.Null(sprite.MoveStep);
        Assert.False(sprite.Moving());
    }

    private sealed class Carrier(CustomNode? owner) : Unit(owner)
    {
        public override bool GetTransporter() => true;
    }
}

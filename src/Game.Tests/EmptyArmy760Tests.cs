using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using NetworkWorld = Aow.Game.Tests.NetworkTroopHoldTests.NetworkWorld;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 760: an army that loses its last unit leaves the map, whichever way the unit goes, and also when the update of
/// the army fails at that moment (docs/specs/deviations.md section 261).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class EmptyArmy760Tests
{
    private const string Failure = "The listener fails.";

    public static TheoryData<WayOut, FailurePlace> Cases()
    {
        TheoryData<WayOut, FailurePlace> cases = [];
        foreach (WayOut way in Enum.GetValues<WayOut>())
        {
            foreach (FailurePlace place in Enum.GetValues<FailurePlace>())
            {
                cases.Add(way, place);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnArmyWithoutUnitsLeavesTheMap(WayOut way, FailurePlace place)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1, currentPlayer: PlayerId.Player1);
        world.Map.Status |= HexSpriteMapStatuses.Activated;
        Player player = world.Map.Players[PlayerId.Player1];
        (Army other, Unit resting) = world.PlaceArmy(x: 1, y: 1, player: PlayerId.Player1);
        // The other army has no view and no upkeep yet, so the hexes that the army saw go dark.
        Unit unit = new WalkingUnit { Holder = EngineFixture.Engine, UnitResource = resting.UnitResource, Player = PlayerId.Player1, UnitId = 9_000, MoraleValue = 50 };
        // The army comes to the map as in the game, and the sprite activates it.
        ArmyHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        Army army = sprite.Army;
        army.SetPlayer(PlayerId.Player1);
        world.Join(army, troop: unit);
        Assert.True(sprite.PlacePrivate(world.Map.MapContainer, hexX: 3, hexY: 3, hexLevel: 0));
        MapField field = world.Field(3, 3);
        Assert.Same(sprite, field.FindArmyHexSprite());
        AssertViewAndUpkeep(world, army);
        bool isFailed = false;
        // The view and the upkeep tell a change inside the update of the army, and the map tells it after that update.
        world.Map.MapChanged += (_, _) => FailOnce(FailurePlace.View);
        player.UpkeepChanged += (_, _) => FailOnce(FailurePlace.Upkeep);
        world.Map.ArmyChanged += (_, e) => FailOnce(e.Army == army ? FailurePlace.Listener : FailurePlace.None);

        Exception? error = Record.Exception(() => Leave(way, army: army, unit: unit, other: other));

        Assert.True(error is null || error.Message == Failure, userMessage: error?.ToString());
        Assert.Equal(place != FailurePlace.None, actual: isFailed);
        Assert.Null(field.FindArmyHexSprite());
        Assert.Empty(field.HexSpriteList.OfType<ArmyHexSprite>());
        Assert.Null(sprite.ArmyOrNull);
        Assert.Same(other, actual: Assert.Single(player.Armies));
        if (way is WayOut.Move or WayOut.JoinSelection or WayOut.JoinAll)
        {
            Assert.Same(other, unit.Owner);
            Assert.Equal(2, other.Units.Count);
        }

        other.Update();
        AssertViewAndUpkeep(world, other);

        void FailOnce(FailurePlace told)
        {
            if (!isFailed && told == place && place != FailurePlace.None && army.Units.Count == 0)
            {
                isFailed = true;
                throw new InvalidOperationException(Failure);
            }
        }
    }

    // The player pays for the units of these armies, and each hex counts the armies that see it.
    private static void AssertViewAndUpkeep(NetworkWorld world, params Army[] armies)
    {
        Assert.Equal(armies.Sum(army => army.Units.Sum(unit => unit.GetUpkeep())), actual: world.Map.Players[PlayerId.Player1].ArmyUpkeep);
        MapLevel level = world.Map.MapContainer[0];
        for (int y = 0; y < level.Height; y++)
        {
            for (int x = 0; x < level.Width; x++)
            {
                int expectedCount = armies.Count(army => HexGeometry.DeltaHexToRadius(army.Location.X, army.Location.Y, x, y) <= army.VisibilityRange());
                Assert.True(expectedCount == level.GetField(x, y).FogCount, userMessage: $"{x},{y}: {level.GetField(x, y).FogCount} instead of {expectedCount}");
            }
        }
    }

    private static void Leave(WayOut way, Army army, Unit unit, Army other)
    {
        switch (way)
        {
            case WayOut.Kill:
                army.Kill(TroopSelection.All(army));
                break;
            case WayOut.Dispose:
                unit.Dispose();
                break;
            case WayOut.NoOwner:
                unit.SetOwner(null);
                break;
            case WayOut.Move:
                unit.SetOwner(other);
                break;
            case WayOut.JoinSelection:
                Assert.Equal(AddUnitsResult.Ok, other.AddUnitSelection(army.Units, units: TroopSelection.All(army)));
                break;
            case WayOut.JoinAll:
                Assert.True(other.AddUnits(army.Units));
                break;
            case WayOut.Clear:
                army.Clear();
                break;
            default:
                throw new InvalidOperationException($"No way {way}.");
        }
    }

    public enum WayOut
    {
        Kill,
        Dispose,
        NoOwner,
        Move,
        JoinSelection,
        JoinAll,
        Clear,
    }

    public enum FailurePlace
    {
        None,
        View,
        Upkeep,
        Listener,
    }

    private sealed class WalkingUnit() : Unit(null)
    {
        public override int Moves => 40;

        public override int GetHitPoints() => 16;

        public override int Hits => 16;

        public override MoveTypes MoveTypes => MoveTypes.Walking;

        public override int GetAbilityLevel(AbilityId abilityId) => 0;

        public override bool GetAbilityEnabled(AbilityId abilityId) => false;

        public override int? GetRace() => null;

        public override int GetUnitMoraleValue(PlayerId? player, int independentRelation) => 50;
    }
}

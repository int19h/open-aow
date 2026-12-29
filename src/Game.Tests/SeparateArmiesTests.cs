using System.Reflection;
using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// Crowded hexes are separated once at load. The stored-move mark is cleared for every army
/// the pass saw, including a pair that no player list holds.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class SeparateArmiesTests
{
    [Fact]
    public void APairOfArmiesWithoutAPlayerForgetsTheStoredMove()
    {
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        MapContainer container = new(map) { Holder = EngineFixture.Engine };
        _ = container.AttachToEngineBeforeChildren(EngineFixture.Engine);
        MapLevel level = new(container) { Holder = EngineFixture.Engine };
        _ = level.AttachToEngineBeforeChildren(EngineFixture.Engine);
        level.CreateMapFieldList(3, 3);
        container.LevelCount = 1;
        container.Width = 3;
        container.Height = 3;
        map.MapContainer = container;
        for (int slot = 0; slot < map.Players.Count; slot++)
        {
            map.Players[slot].PlayerIndex = PlayerId.FromInt32(slot);
        }

        using IDisposable mapScope = EngineFixture.UseMap(map);
        try
        {
            MapField field = map.MapContainer.GetField(1, 1, level: 0);
            ArmyHexSprite first = Place(field);
            ArmyHexSprite second = Place(field);
            ArmyHexSprite shown = field.FindArmyHexSprite() ?? throw new InvalidOperationException("The hex has no army.");
            ArmyHexSprite resting = ReferenceEquals(shown, first) ? second : first;
            RememberStoredMove(shown.Army);

            Assert.Null(shown.Army.Player);
            Assert.Null(resting.Army.Player);
            Assert.True(shown.Army.HadStoredMove());
            Assert.False(resting.Army.HadStoredMove());
            Assert.Equal(2, OwnedArmyCount(field));
            AssertNoPlayerListHolds(map, moving: shown.Army, standing: resting.Army);

            map.SeparateArmies();

            Assert.False(shown.Army.HadStoredMove());
            Assert.False(resting.Army.HadStoredMove());
            Assert.Same(field, resting.Owner);
            Assert.NotSame(field, shown.Owner);
            AssertNoPlayerListHolds(map, moving: shown.Army, standing: resting.Army);
        }
        finally
        {
            map.Dispose();
        }
    }

    private static ArmyHexSprite Place(MapField field)
    {
        ArmyHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        _ = field.AddHexSprite(sprite, hexNumber: 0);
        sprite.SetOwnerWithoutNotify(field);
        sprite.Army.Player = null;
        sprite.Army.Location = field.Location;
        return sprite;
    }

    private static void RememberStoredMove(Army army)
    {
        typeof(Army).GetField(name: "_wasMovingWhenStored", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(obj: army, value: true);
    }

    private static int OwnedArmyCount(MapField field)
    {
        int count = 0;
        foreach (ArmyHexSprite sprite in field.HexSpriteList.OfType<ArmyHexSprite>())
        {
            if (sprite.Owner == field)
            {
                count++;
            }
        }

        return count;
    }

    private static void AssertNoPlayerListHolds(StrategicMap map, Army moving, Army standing)
    {
        for (int slot = 0; slot < map.Players.Count; slot++)
        {
            ArmyCollection armies = map.Players[slot].Armies;
            for (int armyIndex = 0; armyIndex < armies.Count; armyIndex++)
            {
                Assert.NotSame(moving, armies[armyIndex]);
                Assert.NotSame(standing, armies[armyIndex]);
            }
        }
    }
}

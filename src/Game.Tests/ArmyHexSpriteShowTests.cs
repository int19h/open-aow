using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Army.PAS:3316. A direction past the sequence count calls System.@Assert at 0x55791523.
// The file is D:\AoWDev\AoWE\inc\Army.PAS, the message is Invalid Unit Index, and the line is 67561.
[Collection("Engine")]
[EngineState]
public sealed class ArmyHexSpriteShowTests
{
    private const string ArmyInvalidUnitIndex = @"Invalid Unit Index (D:\AoWDev\AoWE\inc\Army.PAS, line 67561)";

    [Fact]
    public void DirectionPastTheSequenceCountCallsTheBinaryAssert()
    {
        GameEngine engine = EngineFixture.Engine;
        StrategicMap map = new(null, holder: engine);
        MapField field = new(null) { Holder = engine };
        ArmyHexSprite sprite = new(field) { Holder = engine };
        try
        {
            sprite.UnitGraphicsResource = new UnitGraphicsResource(null) { Holder = engine };
            sprite.Direction = 8;
            field.SetFogCount(1);
            using IDisposable scope = EngineFixture.UseMap(map);
            AssertionFailedException error = Assert.Throws<AssertionFailedException>(
                () => sprite.Show(0, pixelYSurface: 0, lockedSurface: default));
            Assert.Equal(ArmyInvalidUnitIndex, error.Message);
        }
        finally
        {
            StrategicMap? previous = engine.StrategicMap;
            StrategicMap destroying = new(null, holder: engine) { Status = HexSpriteMapStatuses.Destroying };
            EngineFixture.SetMap(destroying);
            UnitGraphicsResource? resource = sprite.UnitGraphicsResourceOrNull;
            sprite.SetOwner(null);
            sprite.Dispose();
            resource?.Dispose();
            field.Dispose();
            map.Dispose();
            EngineFixture.SetMap(previous);
            destroying.Dispose();
        }
    }

    // Army.PAS:3316 asserts when the direction is not less than the sequence count.
    // Count 4 and direction 4 is that equal index. A check of direction > count skips the assert.
    // Show then reads sequence slot 3 and does not raise AssertionFailedException, so this test fails.
    // Direction 8 with a count of 0 still asserts under that check, and the test above stays green.
    [Fact]
    public void DirectionEqualToTheSequenceCountCallsTheBinaryAssert()
        => AssertDirectionEqualToTheCount(
            create: static (engine, field) => new ArmyHexSprite(field) { Holder = engine },
            expectedMessage: ArmyInvalidUnitIndex);

    // UnitHS.PAS:853. OverviewUnitHexSprite.Show calls this method.
    // A check of direction <= count draws the sequence in slot count - 1.
    [Fact]
    public void UnitDirectionEqualToTheSequenceCountCallsTheBinaryAssert()
        => AssertDirectionEqualToTheCount(
            create: static (engine, field) => new UnitHexSprite(field) { Holder = engine },
            expectedMessage: "Invalid Unit Index (UnitHS.PAS, line 853)");

    // TCUnitHS.pas:336. A standing sprite then draws GetImageSequence(direction - 1).
    // A check of direction <= count draws the sequence in slot count - 1.
    [Fact]
    public void TacticalDirectionEqualToTheSequenceCountCallsTheBinaryAssert()
        => AssertDirectionEqualToTheCount(
            create: static (engine, field) => new TacticalBattleUnitHexSprite(field) { Holder = engine },
            expectedMessage: @"Invalid Unit Index (D:\AoWDev\AoWTC\inc\TCUnitHS.pas, line 4262)");

    private static void AssertDirectionEqualToTheCount(Func<GameEngine, MapField, UnitHexSprite> create, string expectedMessage)
    {
        GameEngine engine = EngineFixture.Engine;
        StrategicMap map = new(null, holder: engine);
        MapField field = new(null) { Holder = engine };
        UnitHexSprite sprite = create(engine, field);
        bool reporting = DrawFault.Reporting;
        try
        {
            sprite.UnitGraphicsResource = new UnitGraphicsResource(null) { Holder = engine };
            for (int index = 0; index < 4; index++)
            {
                sprite.UnitGraphicsResource.Sequences.Add(null);
            }
            sprite.Direction = 4;
            field.SetFogCount(1);
            using IDisposable scope = EngineFixture.UseMap(map);
            // Show catches every exception. DrawFault.Record swallows the assert while reporting is on.
            if (sprite is TacticalBattleUnitHexSprite)
            {
                DrawFault.Reporting = false;
            }

            AssertionFailedException error = Assert.Throws<AssertionFailedException>(
                () => sprite.Show(0, pixelYSurface: 0, lockedSurface: default));
            Assert.Equal(expectedMessage, error.Message);
        }
        finally
        {
            DrawFault.Reporting = reporting;
            StrategicMap? previous = engine.StrategicMap;
            StrategicMap destroying = new(null, holder: engine) { Status = HexSpriteMapStatuses.Destroying };
            EngineFixture.SetMap(destroying);
            UnitGraphicsResource? resource = sprite.UnitGraphicsResourceOrNull;
            // Activate creates Abilities. This sprite never activates, and Deactivate reads the list.
            if (sprite is TacticalBattleUnitHexSprite)
            {
                (MemberNames.Field(typeof(TacticalBattleUnitHexSprite), name: "Abilities") ?? throw new MissingFieldException("Abilities"))
                    .SetValue(obj: sprite, value: new List<CombatAbilityRef>());
            }

            sprite.SetOwner(null);
            sprite.Dispose();
            resource?.Dispose();
            field.Dispose();
            map.Dispose();
            EngineFixture.SetMap(previous);
            destroying.Dispose();
        }
    }
}

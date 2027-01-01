using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>The body of <see cref="GameEngine.SeedFromStrategicMap"/>.</summary>
[Collection("Engine")]
[EngineState]
public sealed class SeedFromStrategicMapTests
{
    // One draw of StrategicMap.Random(16_777_215) from DefendersSeed 33.
    private const int KnownDefendersSeed = 33;
    private const int GameSeedAfterOneDraw = 596_228;
    private const int DefendersSeedAfterOneDraw = 152_634_534;

    [Fact]
    public void OneDrawFromAKnownDefendersSeedReplacesTheGameSeed()
    {
        using GameEngine engine = GameEngine.Create(null, playerInput: PlayerInput.Unattended);
        using StrategicMap map = new(null, holder: engine) { DefendersSeed = KnownDefendersSeed };
        engine.StrategicMap = map;
        map.SynchronizeBegin();
        try
        {
            engine.SeedFromStrategicMap();
        }
        finally
        {
            map.SynchronizeEnd();
        }

        Assert.Equal(GameSeedAfterOneDraw, engine.Random.Seed);
        Assert.Equal(DefendersSeedAfterOneDraw, map.DefendersSeed);
    }
}

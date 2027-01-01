using Aow.Game.Session;

namespace Aow.Game.Tests;

/// <summary>
/// Proves a seed write or a hook landed on the engine under test. A later draw that matches
/// can still come from the shared fixture engine (issue 335).
/// </summary>
internal static class ActiveReceiver
{
    internal static void WriteSeed(GameEngine active, int seed, GameEngine idle)
    {
        Assert.False(ReferenceEquals(active, idle));
        int idleSeed = idle.Random.Seed;
        bool idleSuppress = idle.Hooks.SuppressAI;
        List<RandomTraceEvent> events = [];
        Action<RandomTraceEvent>? previous = active.Random.Trace;
        active.Random.Trace = observed =>
        {
            events.Add(observed);
            previous?.Invoke(observed);
        };
        try
        {
            active.Random.Seed = seed;
        }
        finally
        {
            active.Random.Trace = previous;
        }

        RandomTraceEvent written = Assert.Single(events);
        Assert.Equal(expected: "seed", actual: written.Kind);
        Assert.Null(written.Argument);
        Assert.Equal(expected: seed, actual: written.Result, precision: 0);
        Assert.Equal(expected: seed, actual: written.After);
        Assert.Equal(expected: idleSeed, actual: idle.Random.Seed);
        Assert.Equal(expected: idleSuppress, actual: idle.Hooks.SuppressAI);
    }

    internal static void SetSuppressAI(GameEngine active, bool value, GameEngine idle)
    {
        Assert.False(ReferenceEquals(active, idle));
        int idleSeed = idle.Random.Seed;
        bool idleSuppress = idle.Hooks.SuppressAI;
        active.Hooks.SuppressAI = value;
        Assert.Equal(expected: idleSeed, actual: idle.Random.Seed);
        Assert.Equal(expected: idleSuppress, actual: idle.Hooks.SuppressAI);
    }

    internal static void InvokeHook(GameEngine active, GameEngine idle)
    {
        Assert.False(ReferenceEquals(active, idle));
        int calls = 0;
        int idleSeed = idle.Random.Seed;
        bool idleSuppress = idle.Hooks.SuppressAI;
        Action<Player, GameOverStatus>? activePrevious = active.Hooks.BeforeSetGameOverStatus;
        Action<Player, GameOverStatus>? idleHook = idle.Hooks.BeforeSetGameOverStatus;
        try
        {
            active.Hooks.BeforeSetGameOverStatus = (_, _) => calls++;
            active.Hooks.BeforeSetGameOverStatus.Invoke(null!, GameOverStatus.Won);
            Assert.Equal(expected: 1, actual: calls);
            Assert.True(ReferenceEquals(idleHook, idle.Hooks.BeforeSetGameOverStatus));
            Assert.Equal(expected: idleSeed, actual: idle.Random.Seed);
            Assert.Equal(expected: idleSuppress, actual: idle.Hooks.SuppressAI);
        }
        finally
        {
            active.Hooks.BeforeSetGameOverStatus = activePrevious;
        }
    }
}

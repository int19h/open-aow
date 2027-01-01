using Aow.Game.Net;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>
/// The play of a seat at the moment of a save. The journal holds the decisions, without the text of each view
/// whose decision is closed. The other members are what the save of the game itself leaves out.
/// </summary>
public sealed class SeatCheckpoint
{
    public required int Seat { get; init; }

    public required bool IsTakenOver { get; init; }

    public required SeatClock Clock { get; init; }

    /// <summary>What the seat saw and its journeys, as <see cref="SeatPack"/> writes them against the map of the save.</summary>
    public required string Sightings { get; init; }

    public required IReadOnlyList<SeatJournalEntry> Journal { get; init; }
}

/// <summary>
/// The running state of a game that no save file holds: the seed of the random numbers outside the rules and the
/// counters of the token events. A game that goes on with them takes the same course as the one that was saved.
/// </summary>
public readonly record struct SeatClock
{
    public required int RandomSeed { get; init; }

    public required int TokenCounter { get; init; }

    public required int Round { get; init; }

    internal static SeatClock Read(StrategicMap map)
    {
        TokenExecutor executor = map.TokenManager.TokenExecutor;
        return new SeatClock
        {
            RandomSeed = map.Engine.Random.Seed,
            // A save that a token event writes counts that event. It is over when the game goes on.
            TokenCounter = executor.TokenCounter + (executor.Executing ? 1 : 0),
            Round = executor.Round,
        };
    }

    internal void Restore(StrategicMap map)
    {
        map.Engine.Random.Seed = RandomSeed;
        map.TokenManager.TokenExecutor.RestoreCounters(TokenCounter, round: Round, executeCount: 0);
    }
}

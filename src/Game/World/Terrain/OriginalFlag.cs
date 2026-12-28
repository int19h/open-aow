using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.World.Terrain;

/// <summary>The flag number that a building of the combat map shows for its owner.</summary>
internal static class OriginalFlag
{
    // The flag of a building without an owner.
    private const int Unowned = 32;

    // A player without a race shows the flag of no owner too.
    public static int Of(PlayerId? owner, StrategicMap strategicMap)
        => owner is { } player && strategicMap.Players.GetPlayers(player).PlayerRace is { } race ? race : Unowned;
}

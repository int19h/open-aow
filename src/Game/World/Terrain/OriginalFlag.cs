using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.World.Terrain;

/// <summary>The flag number that a building of the combat map shows for its owner.</summary>
internal static class OriginalFlag
{
    // A player without a race shows the independent flag too.
    public static int Of(PlayerId? owner, StrategicMap strategicMap)
        => owner is { } player && strategicMap.Players[player].PlayerRace is { } race ? race : PlayerStructure.IndependentFlag;
}

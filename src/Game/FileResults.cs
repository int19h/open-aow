using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game;

/// <summary>
/// A map read. <see cref="Map"/> is null when the read returned no map.
/// <see cref="Recorded"/> is the refusal or the continued drop this read stored, or null when it stored none.
/// </summary>
public readonly record struct OpenedMap(GameMap? Map, FileLogRecord? Recorded)
{
    public override int GetHashCode()
        => throw new NotSupportedException("OpenedMap does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// The same read cast to one map class. <see cref="Value"/> is null when the map is missing or is another class.
/// A map of another class is not disposed.
/// </summary>
public readonly record struct Opened<T>(T? Value, FileLogRecord? Recorded)
    where T : class
{
    public override int GetHashCode()
        => throw new NotSupportedException("Opened does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A game load. <see cref="Recorded"/> is set only when <see cref="Loaded"/> is false and the read stored a record.</summary>
public readonly record struct LoadedGame(bool Loaded, FileLogRecord? Recorded)
{
    public override int GetHashCode()
        => throw new NotSupportedException("LoadedGame does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A scenario pick. <see cref="Recorded"/> is the last record this pick stored.</summary>
public readonly record struct MapPick(bool Picked, FileLogRecord? Recorded)
{
    public override int GetHashCode()
        => throw new NotSupportedException("MapPick does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A campaign read beside the installed campaign. A null campaign leaves that campaign in place.</summary>
public readonly record struct ReadCampaign(WorldMapCampaign? Campaign, FileLogRecord? Recorded)
{
    public override int GetHashCode()
        => throw new NotSupportedException("ReadCampaign does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A campaign transfer preview. <see cref="Selected"/> is false when the preview returned no map.</summary>
public readonly record struct SetupSelectionResult(bool Selected, FileLogRecord? Recorded)
{
    public override int GetHashCode()
        => throw new NotSupportedException("SetupSelectionResult does not support identity hashing on the game thread (issue 417).");
}

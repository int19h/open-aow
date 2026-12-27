// Translated from AoWSetup.pas.
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

namespace Aow.Game.Session;

public sealed class RemotePlayer(CustomNode? owner) : EngineObject(owner)
{
    // AoWSetup.pas:266
    public new const int ClassId = 131_682;

    public string Name { get; set; } = "";
    public int RemoteId { get; set; }

    /// <summary>The stored byte of a player that takes any race.</summary>
    private const byte StoredNoPreferredRace = 255;

    /// <summary>The race this player asks for. Null takes any race. A new player starts at race 0, as the stored field did.</summary>
    public int? PreferredRace
    {
        get;
        set => field = value is null or < 0 or StoredNoPreferredRace ? null : value;
    } = 0;

    public MapValidationInfo MapValidation { get; set; }
    public int Version { get; set; }

    // AoWSetup.pas:269
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Name = persister.String("Name", value: Name);
        RemoteId = persister.RawInt32("RemoteId", value: RemoteId);
        PreferredRace = persister.Byte("PreferredRace", value: (byte)(PreferredRace ?? StoredNoPreferredRace));
        MapValidation = persister.Enum("MapValidation", value: MapValidation);
        Version = persister.Int32("Version", value: Version);
    }
}

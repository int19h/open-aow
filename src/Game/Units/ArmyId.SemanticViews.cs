using Aow.Engine;
using Aow.Formats.Tree;

namespace Aow.Game.Units;

public sealed partial class ArmyId
{

    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        Location = persister.PackedCoordinate("Location", value: Location);
        UnitIdsDefault = persister.Int32List(name: "UnitIds", list: UnitIds, defaultValue: UnitIdsDefault);
    }
}

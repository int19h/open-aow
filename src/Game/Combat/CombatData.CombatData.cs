using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Rtl;

namespace Aow.Game.Combat;

public sealed partial class CombatData
{
    public override void Clear()
    {
        base.Clear();
        TurnOrder.Clear();
        Players.Clear();
        CombatObjects.Clear();
        Parties.Clear();
    }

    protected internal override void ForEachForward(EngineNotice notice, Action<EngineObject> visit, Action runAfterChildren)
    {
        base.ForEachForward(notice, visit: visit, runAfterChildren: runAfterChildren);
        visit(CombatObjects);
        visit(Parties);
    }

    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Location = persister.Coordinate(name: "Location", value: Location, width: CoordinateWidth.Int32);
        ImmunityTypes = persister.Set("ImmunityTypes", value: ImmunityTypes);
        AttackerPlayer = persister.Id("AttackerPlayer", value: AttackerPlayer, width: IdWidth.UnsignedByte);
        DefenderPlayer = persister.Id("DefenderPlayer", value: DefenderPlayer, width: IdWidth.UnsignedByte);
        CombatResult = persister.RawByte("CombatResult", value: CombatResult.TruncateToByte());
        Round = persister.Int32("Round", value: Round);
        persister.Object("Players", persistable: Players);
        persister.Object("CombatObjects", persistable: CombatObjects);
        persister.Object("Parties", persistable: Parties);
        Header = persister.String("Header", value: Header);
        AttackerLocation = persister.Coordinate(name: "AttackerLocation", value: AttackerLocation, width: CoordinateWidth.Int32);
        DefeatedLeadersDefault = persister.ByteIdList(name: "DefeatedLeaders", list: DefeatedLeaders, defaultValue: DefeatedLeadersDefault);
        TurnOrderDefault = persister.ByteIdList(name: "TurnOrder", list: TurnOrder, defaultValue: TurnOrderDefault);
        WallType = persister.RawByte("WallType", value: WallType.TruncateToByte());
        WallBreached = persister.Boolean("WallBreached", value: WallBreached);
        InvolvedLeadersDefault = persister.ByteIdList(name: "InvolvedLeaders", list: InvolvedLeaders, defaultValue: InvolvedLeadersDefault);
    }
}

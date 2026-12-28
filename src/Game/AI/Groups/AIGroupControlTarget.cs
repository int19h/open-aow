// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.AI.Groups;

// info. data. location. moves. transporter. status. path strength. data A. data B
public sealed class AIGroupControlTarget(CustomNode? owner) : EngineObject(owner), IOwned<AIGroupControlTargetList>, IOwnedSink<AIGroupControlTargetList>
{
    // A reference list holds the target and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list.
    public new AIGroupControlTargetList Owner => GetOwner<AIGroupControlTargetList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is AIGroupControlTargetList;

    void IOwnedSink<AIGroupControlTargetList>.SetOwner(AIGroupControlTargetList owner) => SetOwner(owner);

    public AITargetInfo Info { get; init; } = new AITargetInfo();

    public AITargetData Data { get; internal set; }
    public MapCoordinate Location { get; internal init; }

    public int MovePoints { get; init; }
    public Troop? Transporter { get; set; }
    public AIGroupTargetFlags Status { get; set; }
    public int PathStrength { get; set; }
    public int DataA { get; set; }
    public int DataB { get; set; }

    // AIGroup.pas:655
    public bool Validate(AIGroupControl control)
    {
        int x = Location.X;
        return x != -1 && GetEngine().StrategicMap.MapContainer.GetField(x, Location.Y, Location.MapLevel).GetAITarget(control, Info) is not null;
    }

    // AIGroup.pas:666
    public int TargetGold => Data.Cost;

    // AIGroup.pas:671
    public int TargetMana => 0;
}

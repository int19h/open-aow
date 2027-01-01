// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.World.Movement;

// target data, location, move points, transporter, path
public sealed class MoveTarget(CustomNode? owner) : EngineObject(owner), IOwned<MoveTargetList>, IOwnedSink<MoveTargetList>
{
    // A reference list holds the target and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list, so the cast never fails.
    public new MoveTargetList Owner => GetOwner<MoveTargetList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is MoveTargetList;

    void IOwnedSink<MoveTargetList>.SetOwner(MoveTargetList owner) => SetOwner(owner);

    public AITargetData Data { get; init; }

    public MapCoordinate Location { get; internal init; }

    public int MovePoints { get; init; }
    public Troop? Transporter { get; init; }
    // The creator of the target sets it next.
    public MovePath MovePath { get; set; } = null!;
}

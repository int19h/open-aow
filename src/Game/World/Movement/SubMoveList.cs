// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Movement;

public sealed class SubMoveList(CustomNode? owner) : OwningNode(owner), IChildList<PathFindingStep>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a PathFindingStep, so the cast never fails.
    public PathFindingStep this[int index] => GetChild<PathFindingStep>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is PathFindingStep;

    int IChildSink<PathFindingStep>.AddChild(PathFindingStep child) => AddChild(child);

    // MoveT.PAS:39
    public PathFindingStep GetSubMove(int index) => this[index];

    // MoveT.PAS:57
    public void Delete(int index) => this[index].Dispose();

    // MoveT.PAS:62
    public int IndexOfMapCoordinate(MapCoordinate location) => this.FindLastIndex(step => location == step.Location);
}

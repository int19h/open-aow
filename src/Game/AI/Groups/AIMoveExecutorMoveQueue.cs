// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.AI.Groups;

// queued moves
public sealed class AIMoveExecutorMoveQueue(CustomNode? owner) : OwningNode(owner), IChildList<AIMoveExecutorMove>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only an AIMoveExecutorMove.
    public new AIMoveExecutorMove this[int index] => GetChild<AIMoveExecutorMove>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is AIMoveExecutorMove;

    int IChildSink<AIMoveExecutorMove>.AddChild(AIMoveExecutorMove child) => AddChild(child);

    // AIGroup.pas:4513
    public void Reset()
    {
        foreach (AIMoveExecutorMove move in this.Reverse())
        {
            move.SetStatus(move.AllUnits(), status: AIMoveExecutorUnitStatus.Ready);
        }

        Clear();
    }
}

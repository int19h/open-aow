// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.AI.Groups;

// The productions that a production control can order, or those that it picked. A picked production is in both lists
// until the next search. The lists name their entries and do not own them.
public class AIGroupUnitProductionList(CustomNode? owner) : OwningNode(owner), IChildList<AIGroupUnitProduction>
{
    /// <summary>The other list of the same production control.</summary>
    internal AIGroupUnitProductionList? OtherList { get; set; }

    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only an AIGroupUnitProduction, so the cast never fails.
    public AIGroupUnitProduction this[int index] => Productions[index];

    protected sealed override bool AcceptsChild(EngineObject child) => child is AIGroupUnitProduction;

    int IChildSink<AIGroupUnitProduction>.AddChild(AIGroupUnitProduction child) => AddChild(child);

    // An entry that leaves its last list is over.
    public override int RemoveChild(EngineObject? child)
    {
        int index = base.RemoveChild(child);
        if (index != -1 && IndexOfChild(child) == -1 && (OtherList is null || OtherList.IndexOfChild(child) == -1))
        {
            ((AIGroupUnitProduction)child!).DropUnit();
        }

        return index;
    }

    /// <summary>The productions of this list, in their stored order.</summary>
    public AIGroupUnitProductionCollection Productions => new(this);

    // AIGroup.pas:2435
    public AIGroupUnitProduction GetUnitProductions(int index) => Productions.GetUnitProductions(index);
}

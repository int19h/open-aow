using Aow.Engine.Nodes;

namespace Aow.Game.Session;

/// <summary>The history of the relations of one player: a list of changes for each other player, from the first one.</summary>
public sealed class DiplomaticRelationHistory(CustomNode? owner) : OwningNode(owner), IChildList<DiplomaticRelationHistoryList>
{
    // AcceptsChild admits only a DiplomaticRelationHistoryList, so the cast never fails.
    public new DiplomaticRelationHistoryList this[int index] => GetChild<DiplomaticRelationHistoryList>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is DiplomaticRelationHistoryList;

    int IChildSink<DiplomaticRelationHistoryList>.AddChild(DiplomaticRelationHistoryList child) => AddChild(child);
}

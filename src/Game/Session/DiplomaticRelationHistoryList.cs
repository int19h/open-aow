// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Session;

public sealed class DiplomaticRelationHistoryList(CustomNode? owner) : OwningNode(owner), IChildList<DiplomaticRelationHistoryItem>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a DiplomaticRelationHistoryItem, so the cast never fails.
    public new DiplomaticRelationHistoryItem this[int index] => GetChild<DiplomaticRelationHistoryItem>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is DiplomaticRelationHistoryItem;

    int IChildSink<DiplomaticRelationHistoryItem>.AddChild(DiplomaticRelationHistoryItem child) => AddChild(child);

    public new const int ClassId = 131_355;

    // Player.PAS:50
    public int LastModifiedOnDay => Count != 0 ? this[Count - 1].Day : 0;

    // Player.PAS:56
    public DiplomaticRelation GetRelationOnDay(int day)
    {
        DiplomaticRelation result = DiplomaticRelation.Unknown;
        int index = 0;
        while (index < Count && this[index].Day <= day)
        {
            result = this[index].Relation;
            index += 1;
        }

        return result;
    }

    // Player.PAS:69
    public void Add(DiplomaticRelation relation, int day)
    {
        _ = new DiplomaticRelationHistoryItem(this)
        {
            Day = day,
            Relation = relation
        };
    }
}

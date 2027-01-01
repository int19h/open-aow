using Aow.Formats.Schema;

namespace Aow.Formats.Tree;

/// <summary>
/// Finds the highest id of a unit that a map names anywhere: the units themselves, the copies of
/// units, and every member that keeps the id of a unit. The unit can be dead (deviations.md section 276).
/// </summary>
internal sealed class UnitIdVisitor(FormatSchema schema, int limit) : TreeMemberVisitor(schema)
{
    // The action of a structure order that rebuilds. Its parameter is the unit that does it.
    private const int RebuildAction = -2;

    /// <summary>The highest id up to the limit, or 0 when the map names no unit.</summary>
    internal int Highest { get; private set; }

    protected override void VisitMember(ObjectNode holder, SchemaClass holderClass, SchemaProperty property, TreeValue value)
    {
        if (!NamesUnit(holder, property))
        {
            return;
        }

        switch (value)
        {
            case IntegerNode number:
                Take(number.Value);
                break;
            case ReferenceNode reference:
                Take(reference.Key);
                break;
            case DefaultListNode list:
                TakeAll(list.Items);
                break;
            case UnitSelectionNode selection:
                TakeAll(selection.Items);
                break;
            default:
                break;
        }
    }

    // The schema says it for each member with a name of a unit in the document. Two members have a number there, and
    // the mark in the schema changes how a document writes them.
    private static bool NamesUnit(ObjectNode holder, SchemaProperty property) => property.Names?.Kind == "Unit" || property.ToString() switch
    {
        "UnitEnchantment.UnitId" => true,
        "StructureTokenEvent.Param" => holder.Find("Action") is IntegerNode { Value: RebuildAction },
        _ => false,
    };

    private void TakeAll(IReadOnlyList<long> ids)
    {
        foreach (long id in ids)
        {
            Take(id);
        }
    }

    // A number above the limit is no id that the game gives.
    private void Take(long id)
    {
        if (id > Highest && id <= limit)
        {
            Highest = (int)id;
        }
    }
}

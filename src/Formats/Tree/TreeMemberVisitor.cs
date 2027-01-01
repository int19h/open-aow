using Aow.Formats.Original;
using Aow.Formats.Schema;

namespace Aow.Formats.Tree;

/// <summary>
/// Visits each stored member of an object and of every object inside it. A member that the class
/// does not have is not visited. A nested document is a member, and its own tree is not visited.
/// </summary>
internal abstract class TreeMemberVisitor(FormatSchema schema)
{
    protected FormatSchema Schema { get; } = schema;

    /// <summary>A member before the objects inside it. The visit can replace the value of the member.</summary>
    protected abstract void VisitMember(ObjectNode holder, SchemaClass holderClass, SchemaProperty property, TreeValue value);

    /// <summary>An object of a class: its members in the stored order.</summary>
    internal virtual void VisitObject(ObjectNode node, SchemaClass schemaClass)
    {
        for (int i = 0; i < node.Members.Count; i++)
        {
            (string name, TreeValue value) = node.Members[i];
            if (schemaClass.PropertyByName(name) is { } property)
            {
                VisitMember(node, holderClass: schemaClass, property, value);
                VisitValue(value, holderClass: schemaClass, property);
            }
        }
    }

    private void VisitValue(TreeValue value, SchemaClass holderClass, SchemaProperty property)
    {
        switch (value)
        {
            case ObjectNode node:
                // A fixed object, alone or in a slot, carries no class name. The schema fixes its class.
                string? className = node.ClassName ?? (property.Codec as FixedObjectCodec)?.ClassName;
                if (className is not null && Schema.Find(className) is { } schemaClass)
                {
                    VisitObject(node, schemaClass);
                }

                break;
            case ChildListNode children:
                VisitValues(children.Children, holderClass, property);
                break;
            case SlotListNode slots:
                VisitValues([.. slots.Entries.Select(static entry => entry.Value)], holderClass, property);
                break;
            case SequenceNode sequence:
                VisitValues(sequence.Items, holderClass, property);
                break;
            case ListNode list:
                VisitValues(list.Items, holderClass, property);
                break;
            case GridNode grid:
                SchemaClass fieldClass = MapFieldsCodec.TreeFieldClass(Schema, ownerClass: holderClass, property);
                foreach (ObjectNode field in grid.Fields)
                {
                    VisitObject(field, schemaClass: fieldClass);
                }

                break;
            default:
                break;
        }
    }

    private void VisitValues(IReadOnlyList<TreeValue> values, SchemaClass holderClass, SchemaProperty property)
    {
        foreach (TreeValue value in values)
        {
            VisitValue(value, holderClass, property);
        }
    }
}

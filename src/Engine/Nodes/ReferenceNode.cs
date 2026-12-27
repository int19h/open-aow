// Translated from Engine.pas.
using Aow.Formats.Tree;

namespace Aow.Engine.Nodes;

// a TENode that lists objects owned elsewhere
public class ReferenceNode(CustomNode? owner) : OwningNode(owner)
{

    // Engine.pas:8144
    public override void Clear() => ClearChildren();

    // Engine.pas:8157
    // The original write made the list the owner of each child without one, stored the children
    // it owned and cleared those owners again. The tree stores the same children through
    // ReferenceChildren and leaves the owners alone.
    public override void PersistChildren(IPersister persister)
        => persister.Children("Children", children: new ReferenceChildren(this));

    // Engine.pas:8152
    public override void DestroyAllChildren() => Clear();

    // Engine.pas:8177
    public override int RemoveChild(EngineObject? child) => DropChild(child);

    // Engine.pas:8183
    public override int AddChild(EngineObject? child)
    {
        CheckChild(child);
        // A reference list takes no empty slot. Every caller passes an object, and a null fails on this read.
        if (child!.Owner == this)
        {
            child.SetOwnerWithoutNotify(null);
        }

        _ = AppendChild(child);
        return Count - 1;
    }
}

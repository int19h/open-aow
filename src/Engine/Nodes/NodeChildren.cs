using Aow.Formats.Tree;

namespace Aow.Engine.Nodes;

public sealed class NodeChildren(CustomNode node) : IChildCollection
{
    public int Count => node.Count;

    public IPersistable? Get(int index) => node.GetChild(index);

    public bool IsStored(int index)
    {
        EngineObject? child = node.GetChild(index);
        return child is not null && child.Owner == node
            && !child.GetControlStyle().Contains(EngineServices.Shared)
            && child.GetControlStyle().Contains(EngineServices.Stored);
    }

    public int Slot(int index) => index;

    public bool KeepIndex => node.GetControlStyle().Contains(EngineServices.KeepIndex);

    public int? MaximumSlot => (node as IChildSlotLimit)?.MaximumSlot;

    // IChildCollection takes IPersistable. A child of this node is an engine object, and the cast stays.
    public void Attach(IPersistable child) => ((EngineObject)child).SetOwnerWithoutNotify(node);

    public void Place(int slot, IPersistable child)
    {
        EngineObject engineObject = (EngineObject)child;
        engineObject.SetOwnerWithoutNotify(null);
        if (KeepIndex)
        {
            engineObject.SetArrayOwner(node, index: slot);
        }
        else
        {
            engineObject.SetOwner(node);
        }
    }
}

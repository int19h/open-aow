// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Rtl;

namespace Aow.Game.World.Structures;

// production control
public class ProductionQueue(CustomNode? owner) : OwningNode(owner), IChildList<ProductionItem>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a ProductionItem, so the cast never fails.
    public new ProductionItem this[int index] => GetChild<ProductionItem>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is ProductionItem;

    int IChildSink<ProductionItem>.AddChild(ProductionItem child) => AddChild(child);

    // The control sets itself in the initializer that creates its queue.
    public ProductionControl ProductionControl { get; init; } = null!;

    /// <summary>The item in the slot, or null when the queue has no such slot.</summary>
    public ProductionItem? GetItemOrNull(int index) => this.ItemOrNull(index);

    // Structur.PAS:100
    public int IndexOf(ProductionOrder order) => this.FindLastIndex(item => item.Order == order);
}

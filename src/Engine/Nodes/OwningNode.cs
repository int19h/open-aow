// Translated from Engine.pas.
using Aow.Engine.Collections;
using Aow.Rtl;

namespace Aow.Engine.Nodes;

// _children
public class OwningNode : CustomNode
{
    // Engine.pas:2861
    public new const int ClassId = 256;

    // Engine.pas:2807
    public OwningNode(CustomNode? owner) : this(null, owner) { }

    private protected OwningNode(ConstructionContext? context, CustomNode? owner) : base(context, owner) => _children = [];

    // The child slots. Every write of a child goes through AddChild, SetChild, InsertChild or the
    // members below, so the child check in CheckChild sees each child that enters.
    private readonly List<EngineObject?> _children;

    // Engine.pas:2833
    public override void Clear()
    {
        int index = Count - 1;
        EngineObject? child;
        for (; index >= 0; index -= 1)
        {
            child = _children.ItemOrNull(index);
            if (child is not null && child.Owner == this)
            {
                if (!child.GetControlStyle().Contains(EngineServices.Shared))
                {
                    child.Dispose();
                }
                else
                {
                    child.Clear();
                }
            }
        }

        if (Count != 0)
        {
            index = Count - 1;
            for (; index >= 0; index -= 1)
            {
                child = _children.ItemOrNull(index);
                if (child is not null)
                {
                    if (!(child.Owner == this && child.GetControlStyle().Contains(EngineServices.Shared)))
                    {
                        _ = RemoveChild(child);
                    }
                }
            }

            index = _children.Count - 1;
            while (index >= 0 && _children.ItemOrNull(index) is null)
            {
                _children.RemoveAt(index);
                index -= 1;
            }
        }

        ChildrenChanged();
    }

    // Engine.pas:2866
    public override EngineObject? GetChild(int index) => _children.ItemOrNull(index);

    // Engine.pas:2871
    public override void SetChild(int index, EngineObject? child)
    {
        CheckChild(child);
        while (index >= Count)
        {
            _children.Add(null);
        }

        if (_children[index] is { } previous && previous.Owner == this)
        {
            // The slot takes the new child even when the disposal of the old one throws (deviations.md section 274).
            try
            {
                previous.Dispose();
            }
            finally
            {
                if (index >= _children.Count)
                {
                    _children.Add(child);
                }
                else
                {
                    _children[index] = child;
                }
            }
        }
        else
        {
            _children[index] = child;
        }

        ChildrenChanged();
    }

    // Engine.pas:2879. The base constructor and the disposal of a half-built node ask for the count before the list exists.
    public override int Count => _children?.Count ?? 0;

    // Engine.pas:2819
    public override void DestroyAllChildren()
    {
        Clear();
        if (Count != 0)
        {
            for (int i = _children.Count - 1; i >= 0; i--)
            {
                EngineObject? child = _children[i];
                if (child is not null && child.Owner == this)
                {
                    child.Dispose();
                }
            }
        }

        ChildrenChanged();
    }

    // Engine.pas:2884. Reads _children[i] (non-owned) and _children[i] (owned), skipping null
    // slots only under KeepIndex and throwing NullReferenceException otherwise. A visit can take more than
    // one child out of the list, and the walk then goes on at the last child that is left.
    protected internal override void ForEachBelow(EngineNotice notice, Action<EngineObject> visit)
    {
        List<EngineObject?> children = _children;
        if (GetControlStyle().Contains(EngineServices.KeepIndex))
        {
            if (!notice.OwnedOnly)
            {
                for (int i = children.Count - 1; i >= 0; i = Math.Min(i, children.Count) - 1)
                {
                    if (children[i] is { } node)
                    {
                        visit(node);
                    }
                }
            }
            else
            {
                for (int i = children.Count - 1; i >= 0; i = Math.Min(i, children.Count) - 1)
                {
                    if (children[i] is not null)
                    {
                        EngineObject node = children[i]!;
                        if (node.Owner == this)
                        {
                            visit(node);
                        }
                    }
                }
            }
        }
        else
        {
            if (!notice.OwnedOnly)
            {
                for (int i = children.Count - 1; i >= 0; i = Math.Min(i, children.Count) - 1)
                {
                    EngineObject node = children[i] ?? throw new NullReferenceException();
                    visit(node);
                }
            }
            else
            {
                for (int i = children.Count - 1; i >= 0; i = Math.Min(i, children.Count) - 1)
                {
                    EngineObject node = children[i] ?? throw new NullReferenceException();
                    if (node.Owner == this)
                    {
                        visit(node);
                    }
                }
            }
        }
    }

    // Engine.pas:2981
    public override int RemoveChild(EngineObject? child)
    {
        int result;
        if (GetControlStyle().Contains(EngineServices.KeepIndex))
        {
            result = _children.IndexOf(child);
            if (result != -1)
            {
                _children[result] = null;
            }
        }
        else
        {
            result = _children.IndexOf(child);
            if (result >= 0)
            {
                _children.RemoveAt(result);
            }
            ChildrenChanged();
            return result;
        }

        ChildrenChanged();
        return result;
    }

    // Engine.pas:2992
    public override int AddChild(EngineObject? child)
    {
        CheckChild(child);
        _children.Add(child);
        ChildrenChanged();
        return _children.Count - 1;
    }

    // Inserts the child at index after the check AddChild makes. TTokenEventList.Insert writes the
    // list directly, and TokenEventList inserts through this instead.
    public void InsertChild(int index, EngineObject child)
    {
        CheckChild(child);
        _children.Insert(index, item: child);
        ChildrenChanged();
    }

    // Engine.pas:2998
    // In range the list indexer returns List[i]. EngineClass caches on the children the loop would cache.
    public override EngineObject? FindChild(int classId) => _children.FirstOrDefault(child => child is not null && classId == child.EngineClass.ClassId);

    // Engine.pas:3016. FindLastIndex walks the indexer from the last slot, as the loop does.
    public override int FindChildIndex(EngineObject? child) => _children.FindLastIndex(candidate => candidate == child);

    // Engine.pas:2813
    public override void Dispose()
    {
        base.Dispose();
        ChildrenChanged();
    }

    // The child in slot index, with the range check of TList.Get. GetChild reads the slot without it.
    public EngineObject? this[int index] => _children[index];

    // The index selects the child. A child of another class throws, the same way the call site did.
    // The slot is a filled one. A reader of a list with empty slots reads the untyped form and tests it.
    public override T GetChildInRange<T>(int index) => (T)this[index]!;

    // The first slot that holds the child, or -1. FindChildIndex searches from the last slot.
    public int IndexOfChild(EngineObject? child) => _children.IndexOf(child);

    // The members below reorder or drop child slots as the original's direct writes of FChildren
    // do: no change notification. A sort takes a comparer of the child
    // type a typed list admits. The lists that sort this way hold no empty slot, so their comparers
    // take none.
    public void SortChildren<T>(Comparison<T> compare)
        where T : EngineObject
    {
        DelphiListOperations.TraceSort?.Invoke(_children, compare);
        _children.SortDelphi((left, right) => compare((T)left!, (T)right!));
        ChildrenChanged();
    }

    // Keeps the order of equal children.
    public void SortChildrenStable<T>(Comparison<T> compare)
        where T : EngineObject
    {
        DelphiListOperations.TraceSort?.Invoke(_children, compare);
        _children.SortStable((left, right) => compare((T)left!, (T)right!));
        ChildrenChanged();
    }

    public void MoveChild(int current, int target)
    {
        _children.Move(current, target: target);
        ChildrenChanged();
    }

    public void ExchangeChildren(int first, int second)
    {
        _children.Exchange(first, second: second);
        ChildrenChanged();
    }

    // Removes the first slot that holds the child and returns its index, or -1.
    public int DropChild(EngineObject? child)
    {
        int result = _children.IndexOf(child);
        if (result >= 0)
        {
            _children.RemoveAt(result);
        }
        ChildrenChanged();
        return result;
    }

    protected void DeleteChildAt(int index)
    {
        _children.RemoveAt(index);
        ChildrenChanged();
    }

    // Drops every slot without disposing or releasing a child.
    public void ClearChildren()
    {
        _children.Clear();
        ChildrenChanged();
    }

    // Appends the child after the check AddChild makes, for an AddChild override that keeps its
    // own bookkeeping.
    protected int AppendChild(EngineObject? child)
    {
        CheckChild(child);
        _children.Add(child);
        ChildrenChanged();
        return _children.Count - 1;
    }

    protected virtual void ChildrenChanged()
    {
    }
}

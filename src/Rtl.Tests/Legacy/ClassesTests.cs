
using Assert = Xunit.Assert;

namespace Aow.Rtl.Tests;

public sealed class ClassesTests
{
    private sealed class Identical
    {
        public override bool Equals(object? other) => other is Identical;
        public override int GetHashCode() => 0;
    }

    [Fact]
    public void ListPropertiesAndErrorsFollowSource()
    {
        // CLASSES.PAS:1435..1619, including pointer identity and Count's zero fill.
        Identical first = new();
        Identical equal = new();
        DelphiList<Identical> list = [];
        _ = Assert.Throws<ArgumentOutOfRangeException>(list.First);
        _ = Assert.Throws<ArgumentOutOfRangeException>(list.Last);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list[-1]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list[0] = first);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Count = -1);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Capacity = -1);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Count = 134_217_728);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Capacity = 134_217_728);
        _ = list.Add(first);
        Assert.Equal(-1, list.IndexOf(equal));
        Assert.Same(first, list.List[0]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Capacity = 0);
        list[0] = equal;
        Assert.Same(equal, list[0]);
        list.Count = 3;
        Assert.Equal(4, list.Capacity);
        Assert.Null(list[1]);
        Assert.Null(list[2]);
        list.Count = 1;
        list.Count = 5;
        Assert.Equal(5, list.Capacity);
        Assert.All(list.List.Skip(1), action: Assert.Null);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Exchange(0, second: 5));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Exchange(-1, second: 0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Move(0, target: 5));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => list.Move(-1, target: 0));
        list.Move(-1, target: -1);
        Assert.Same(list, list.Expand());
        Assert.Equal(9, list.Capacity);
        Assert.Equal("problem 7", Assert.Throws<ArgumentOutOfRangeException>(() => DelphiListCore.Error("problem %d", value: 7)).Message);
        list.Dispose();
        Assert.Empty(list);
        Assert.Empty(list.List);
    }

    private sealed class Assigned : Persistent
    {
        internal Persistent? Target { get; private set; }

        protected internal override void AssignTo(Persistent target) => Target = target;
    }

    private sealed class Owned(Persistent owner) : Persistent
    {
        public override Persistent GetOwner() => owner;
    }

    [Fact]
    public void PersistentAssignDispatchAndNamePaths()
    {
        using         // CLASSES.PAS:1817..1857.
                Persistent target = new();
        Assigned source = new();
        target.Assign(source);
        Assert.Same(target, source.Target);
        Assert.Equal("Cannot assign a nil to a Persistent", Assert.Throws<FormatException>(() => target.Assign(null)).Message);
        Assert.Equal("Cannot assign a Persistent to a Persistent", Assert.Throws<FormatException>(() => target.Assign(new Persistent())).Message);
        Assert.Null(target.GetOwner());
        Assert.Equal("Persistent", target.GetNamePath());
        Assert.Equal("Persistent.Owned", new Owned(target).GetNamePath());
        Assert.Equal("Owned", new Owned(new Component(null)).GetNamePath());
        target.DefineProperties(null);
    }

    private sealed class Watched(List<string> log) : Component
    {
        public override void Notification(Component component, Operation operation)
        {
            log.Add($"notify {Name} {component.Name} {operation} destroying={component.ComponentState.Contains(ComponentStates.Destroying)}");
            base.Notification(component, operation);
        }

        public override void Dispose()
        {
            log.Add($"destroy {Name} owner={Owner?.Name} state={ComponentState.Contains(ComponentStates.Destroying)}");
            base.Dispose();
        }

        internal void Loading() => ComponentState |= ComponentStates.Loading;
    }

    [Fact]
    public void ComponentsValidateNamesAndExposeSourceParentHooks()
    {
        // CLASSES.PAS:6170..6329. Parent and child hooks are empty in TComponent itself.
        Component owner = new(null) { Name = "Root", Tag = 42 };
        Component first = new(owner) { Name = "A_1" };
        Component second = new(owner) { Name = "B" };
        Assert.Same(owner, first.Owner);
        Assert.Same(owner, first.GetOwner());
        Assert.Equal(2, owner.ComponentCount);
        Assert.Same(first, owner.Components[0]);
        Assert.Equal(42, owner.Tag);
        Assert.Equal("A_1", first.GetNamePath());
        Assert.Same(first, owner.FindComponent("a_1"));
        Assert.Null(owner.FindComponent(""));
        Assert.Null(owner.FindComponent("missing"));
        _ = Assert.Throws<ArgumentException>(() => second.Name = "a_1");
        foreach (string name in new string[] { "1abc", "bad-name", "a b", "\xe0", "x\0y" })
        {
            _ = Assert.Throws<ArgumentException>(() => second.Name = name);
        }

        first.Name = "a_1";
        first.Name = "a_1";
        first.ComponentIndex = 99;
        Assert.Same(first, owner.Components[1]);
        first.ComponentIndex = -1;
        Assert.Same(first, owner.Components[0]);
        first.ComponentIndex = 0;
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => owner.Components[2]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new Component(null).Components[0]);
        Assert.False(first.HasParent());
        Assert.Null(first.ParentComponent);
        int calls = 0;
        owner.GetChildren(_ => calls++, root: owner);
        Assert.Equal(0, calls);
        owner.SetChildOrder(first, order: 1);
        Assert.Equal(0, first.ComponentIndex);
        owner.DefineProperties(null);
        owner.Loaded();
        owner.RemoveComponent(first);
        Assert.Null(first.Owner);
        Assert.Equal(-1, first.ComponentIndex);
        first.ComponentIndex = 0;
        owner.InsertComponent(first);
        Assert.Equal(1, first.ComponentIndex);
        using Component duplicate = new(null) { Name = "B" };
        _ = Assert.Throws<ArgumentException>(() => owner.InsertComponent(duplicate));
        Assert.Null(duplicate.Owner);
        owner.DestroyComponents();
        Assert.Equal(0, owner.ComponentCount);
        Assert.Null(first.Owner);
        Assert.Null(second.Owner);
        owner.Dispose();
    }

    [Fact]
    public void ComponentDestructionNotifiesThenMarksThenDestroysLastChildFirst()
    {
        // CLASSES.PAS:6024..6052 and :6112..6154.
        List<string> log = [];
        Watched root = new(log) { Name = "root" };
        Watched firstChild = new(log) { Name = "a" };
        Watched secondChild = new(log) { Name = "b" };
        Watched observer = new(log) { Name = "observer" };
        root.InsertComponent(firstChild);
        root.InsertComponent(secondChild);
        root.FreeNotification(observer);
        root.FreeNotification(observer);
        log.Clear();
        root.Dispose();
        Assert.Equal(new[] { "destroy root owner= state=False", "notify observer root Remove destroying=False", "destroy b owner= state=True", "destroy a owner= state=True" }, log);
        Assert.True(root.ComponentState.Contains(ComponentStates.Destroying));
        Assert.True(firstChild.ComponentState.Contains(ComponentStates.Destroying));
        Assert.False(root.ComponentState.Contains(ComponentStates.Designing));
        log.Clear();
        observer.Dispose();
        _ = Assert.Single(log);
        Watched loading = new(log);
        loading.Loading();
        Assert.True(loading.ComponentState.Contains(ComponentStates.Loading));
        loading.Loaded();
        Assert.False(loading.ComponentState.Contains(ComponentStates.Loading));
        Component owner = new(null);
        firstChild = new Watched(log) { Name = "a" };
        secondChild = new Watched(log) { Name = "b" };
        owner.InsertComponent(firstChild);
        owner.InsertComponent(secondChild);
        firstChild.FreeNotification(secondChild);
        log.Clear();
        firstChild.Dispose();
        Assert.Equal(1, owner.ComponentCount);
        Assert.Contains(log, line => line.StartsWith("notify b a Remove", comparisonType: StringComparison.Ordinal));
        owner.Dispose();
        using Component tree = new(null);
        Component leaf = new(new Component(tree));
        tree.Destroying();
        tree.Destroying();
        Assert.True(leaf.ComponentState.Contains(ComponentStates.Destroying));
    }

    [Fact]
    public void ComponentConstructorInsertsAndDestroyRemovesOwnerMembership()
    {
        using Component owner = new(null);
        Component instance = new(owner);
        Assert.Same(owner, instance.Owner);
        Assert.Equal(1, owner.ComponentCount);
        Assert.Same(instance, owner.Components[0]);
        instance.Dispose();
        Assert.Null(instance.Owner);
        Assert.Equal(0, owner.ComponentCount);
    }

    [Fact]
    public void PublishedAttributeStoresItsDefault()
    {
        Assert.Null(new PublishedAttribute().DefaultValue);
        Assert.Equal("base", new PublishedAttribute("base").DefaultValue);
    }
}

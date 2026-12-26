namespace Aow.Rtl.Tests;

public sealed class StringListGenericTests
{
    private sealed record Tagged(int Id);

    [Fact]
    public void ObjectsAreTypedAndOtherClassesAreRefused()
    {
        Tagged first = new(1);
        Tagged second = new(2);
        DelphiStringList<Tagged> list = [];
        Assert.Equal(0, list.AddObject("b", item: first));
        list.InsertObject(0, value: "a", item: second);
        _ = list.Add("c");
        Tagged? read = list.Objects[1];
        Assert.Same(first, read);
        Assert.Same(second, list.Objects[0]);
        Assert.Null(list.Objects[2]);
        Assert.Equal(1, list.IndexOfObject(first));

        DelphiStringCollection untyped = list;
        _ = Assert.Throws<ArgumentException>(() => untyped.Objects[2] = new object());
        // The base adds the string before it stores the object, so the string stays with an empty slot.
        _ = Assert.Throws<ArgumentException>(() => untyped.AddObject("d", item: "text"));
        Assert.Null(list.Objects[3]);
        list.Delete(3);
        untyped.Objects[2] = first;
        Assert.Same(first, list.Objects[2]);

        list.Exchange(0, second: 1);
        list.Move(2, target: 0);
        Assert.Equal(["c", "b", "a"], Enumerable.Range(0, list.Count).Select(index => list[index]));
        Assert.Equal([first, first, second], Enumerable.Range(0, list.Count).Select(index => list.Objects[index]));

        DelphiStringList<Tagged> copy = [];
        copy.AddStrings(list);
        Assert.Same(second, copy.Objects[2]);
        DelphiStringList mixed = [];
        _ = mixed.AddObject("x", item: new object());
        _ = Assert.Throws<ArgumentException>(() => copy.AddStrings(mixed));
    }
}

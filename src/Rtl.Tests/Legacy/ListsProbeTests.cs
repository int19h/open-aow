
namespace Aow.Rtl.Tests;

public sealed class ListsProbeTests
{
    private sealed class Item(int id, int key)
    {
        internal int Id { get; } = id;
        internal int Key { get; set; } = key;
    }

    private sealed class ObjectId(int id) { internal int Id { get; } = id; }

    [ProbeFact("lists")]
    public void ListsFixture()
    {
        ProbeLines probe = new("lists");
        DelphiList<Item> list = [];
        Item[] items = [.. Enumerable.Range(0, count: 257).Select(itemIndex => new Item(itemIndex, key: itemIndex % 3))];
        void State(string tag)
        {
            probe.Fact($"{tag}_count", value: list.Count);
            probe.Fact($"{tag}_capacity", value: list.Capacity);
            for (int itemIndex = 0; itemIndex < list.Count; itemIndex++)
            {
                probe.Fact($"{tag}_item_{itemIndex}", value: list[itemIndex] is Item item ? item.Id : "nil");
            }
        }
        probe.Fact("growth_initial_capacity", value: list.Capacity);
        for (int itemIndex = 0; itemIndex < 140; itemIndex++)
        {
            probe.Fact($"growth_add_index_{itemIndex}", value: list.Add(items[itemIndex]));
            probe.Fact($"growth_capacity_{itemIndex}", value: list.Capacity);
        }
        list.Clear();
        State("clear");
        for (int itemIndex = 0; itemIndex < 4; itemIndex++)
        {
            _ = list.Add(items[itemIndex]);
        }

        State("filled_four");
        list.Insert(0, item: items[4]);
        State("insert_start");
        list.Insert(3, item: items[5]);
        State("insert_middle");
        list.Insert(list.Count, item: items[6]);
        State("insert_end");
        probe.Fact("indexof_present", value: list.IndexOf(items[5]));
        probe.Fact("indexof_absent", value: list.IndexOf(items[99]));
        probe.Fact("indexof_nil_absent", value: list.IndexOf(null));
        list.Exchange(0, second: list.Count - 1);
        State("exchange");
        list.Delete(2);
        State("delete_middle");
        list.Delete(0);
        State("delete_first");
        list.Delete(list.Count - 1);
        State("delete_last");
        _ = list.Add(null);
        list.Insert(1, item: null);
        _ = list.Add(items[1]);
        State("nil_entries");
        probe.Fact("indexof_nil", value: list.IndexOf(null));
        list.Pack();
        State("pack");
        probe.Fact("remove_present", value: list.Remove(items[1]));
        State("remove");
        probe.Fact("remove_absent", value: list.Remove(items[99]));
        list.Move(0, target: list.Count - 1);
        State("move");
        probe.Fact("first_identity", value: list.First()!.Id);
        probe.Fact("last_identity", value: list.Last()!.Id);
        list.Capacity = list.Count;
        State("capacity_exact");
        _ = list.Expand();
        State("expand_full");
        _ = list.Expand();
        State("expand_spare");
        probe.Fact("delete_outside", value: probe.Thrown(() => list.Delete(list.Count)));
        probe.Fact("insert_outside", value: probe.Thrown(() => list.Insert(-1, item: null)));
        foreach (int capacity in new[] { 8, 64 })
        {
            list.Clear();
            list.Capacity = capacity;
            for (int itemIndex = 0; itemIndex < capacity; itemIndex++)
            {
                _ = list.Add(items[itemIndex]);
            }

            _ = list.Expand();
            State($"expand_capacity{capacity}");
        }
        for (int pattern = 0; pattern <= 2; pattern++)
        {
            foreach (int itemCount in new[] { 0, 1, 2, 3, 4, 5, 7, 8, 9, 16, 17, 32, 64, 65, 100, 257 })
            {
                list.Clear();
                for (int itemIndex = 0; itemIndex < itemCount; itemIndex++)
                {
                    items[itemIndex].Key = pattern switch { 0 => 0, 1 => itemIndex % 3, _ => (itemCount - itemIndex) % 5 };
                    _ = list.Add(items[itemIndex]);
                }
                list.Sort((left, right) => left!.Key - right!.Key);
                for (int itemIndex = 0; itemIndex < itemCount; itemIndex++)
                {
                    probe.Fact($"sort_{pattern}_{itemCount}_id_{itemIndex}", value: list[itemIndex]!.Id);
                    probe.Fact($"sort_{pattern}_{itemCount}_key_{itemIndex}", value: list[itemIndex]!.Key);
                }
                probe.Fact($"sort_{pattern}_{itemCount}_count", value: list.Count);
            }
        }

        DelphiStringList sl = [];
        void StringState(string tag)
        {
            probe.Fact($"{tag}_count", value: sl.Count);
            for (int itemIndex = 0; itemIndex < sl.Count; itemIndex++)
            {
                probe.Fact($"{tag}_text_{itemIndex}", value: $"[{sl[itemIndex]}]");
                probe.Fact($"{tag}_object_{itemIndex}", value: (sl.Objects[itemIndex] as ObjectId)?.Id ?? 0);
            }
        }
        void Add(string tag, string text, int id)
        {
            try
            {
                probe.Fact($"{tag}_index", value: sl.AddObject(text, item: new ObjectId(id)));
            }
            catch (Exception error)
            {
                probe.Fact($"{tag}_error", value: probe.DelphiName(error));
            }
            StringState(tag);
        }
        void Lookup(string tag, string text)
        {
            (bool found, int at) = sl.Find(text);
            probe.Fact($"{tag}_found", value: found ? 1 : 0);
            probe.Fact($"{tag}_insertion_index", value: at);
            probe.Fact($"{tag}_indexof", value: sl.IndexOf(text));
        }
        probe.Fact("default_sorted", value: sl.Sorted ? 1 : 0);
        probe.Fact("default_duplicates", value: (int)sl.Duplicates);
        for (int duplicatesMode = 0; duplicatesMode < 3; duplicatesMode++)
        {
            sl.Sorted = false;
            sl.Clear();
            sl.Duplicates = (Duplicates)duplicatesMode;
            Add($"unsorted_{duplicatesMode}_z", text: "zeta", id: 1);
            Add($"unsorted_{duplicatesMode}_b", text: "Beta", id: 2);
            Add($"unsorted_{duplicatesMode}_a", text: "alpha", id: 3);
            Add($"unsorted_{duplicatesMode}_duplicate", text: "ALPHA", id: 4);
            Lookup($"unsorted_{duplicatesMode}_lookup", text: "Alpha");
            Lookup($"unsorted_{duplicatesMode}_missing", text: "delta");
            sl.Sorted = true;
            StringState($"enabled_sorted_{duplicatesMode}");
            Lookup($"enabled_{duplicatesMode}_lookup", text: "alpha");
            sl.Clear();
            Add($"sorted_{duplicatesMode}_z", text: "zeta", id: 1);
            Add($"sorted_{duplicatesMode}_b", text: "Beta", id: 2);
            Add($"sorted_{duplicatesMode}_a", text: "alpha", id: 3);
            Add($"sorted_{duplicatesMode}_duplicate", text: "ALPHA", id: 4);
            Add($"sorted_{duplicatesMode}_same", text: "alpha", id: 5);
            Add($"sorted_{duplicatesMode}_empty", text: "", id: 6);
            Add($"sorted_{duplicatesMode}_prefix", text: "alp", id: 7);
            Lookup($"sorted_{duplicatesMode}_lookup", text: "Alpha");
            Lookup($"sorted_{duplicatesMode}_before", text: "!");
            Lookup($"sorted_{duplicatesMode}_between", text: "delta");
            Lookup($"sorted_{duplicatesMode}_after", text: "zzzz");
            Lookup($"sorted_{duplicatesMode}_empty_lookup", text: "");
            probe.Fact($"sorted_{duplicatesMode}_insert_error", value: probe.Thrown(() => sl.Insert(0, value: "illegal")));
        }
        sl.Clear();
        (bool emptyFound, int emptyIndex) = sl.Find("absent");
        probe.Fact("empty_find", value: emptyFound ? 1 : 0);
        probe.Fact("empty_find_index", value: emptyIndex);
        probe.Fact("empty_indexof", value: sl.IndexOf("absent"));
        probe.End();
    }
}

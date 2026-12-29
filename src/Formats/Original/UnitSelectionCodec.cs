using Aow.Formats.Json;
using Aow.Formats.Mapping;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>
/// Selected unit ids with a distinct live all-units value, stored as a byte in the original.
/// Original absence is an empty snapshot. Own-document absence is live all.
/// </summary>
internal sealed class UnitSelectionCodec : PropertyCodec
{
    internal override bool AcceptsDocumentArray(int version) => true;

    internal override IReadOnlyList<string>? DocumentMembers(SchemaClass ownerClass) => ["SelectedUnits"];

    internal override void WriteMembers(TreeValue? value, JsonObject json, Residue residue, DocumentSite site)
    {
        JsonValue? written = value is null ? new JsonArray() : WriteTree(value, site);
        if (written is not null)
        {
            _ = json.Add("SelectedUnits", site.Property!.NamesIn(site.Form)?.For(site.Engine).Write(written, site) ?? written);
        }
    }

    internal override TreeValue? ReadMembers(JsonObject document, StoredResidue residue, DocumentSite site)
    {
        if (document["SelectedUnits"] is not { } stated)
        {
            return new UnitSelectionNode(isAll: true, items: OfferedIds(site.Parent, site.OwnerClass));
        }

        JsonValue value = site.Property!.NamesIn(site.Form)?.For(site.Engine).Read(stated, site.Context, site.Path, member: "SelectedUnits", site.Owner) ?? stated;
        return ReadTree(value, site);
    }

    internal override bool StoresImage(TreeValue value) => value switch
    {
        UnitSelectionNode selection => selection.IsAll || selection.Items.Count != 0,
        IntegerNode mask => mask.Value != 0,
        _ => throw new InvalidOperationException("A unit selection has the wrong tree type."),
    };

    internal override void WriteImage(TreeValue value, EncodeContext context, ByteBuffer data, ImageFrame frame)
    {
        IReadOnlyList<long> offered = OfferedIds(frame.Parent, frame.OwnerClass);
        UnitSelectionNode selection = Selection(value, frame.Parent, frame.OwnerClass, (code, message, id) => context.Fail(code, message, at: null, frame.Path, value: Text(id)));
        Check(selection, offered: offered, (code, message, id) => context.Fail(code, message, at: null, frame.Path, value: Text(id)));
        data.Byte((byte)Mask(selection, offered: offered, (code, message, id) => context.Fail(code, message, at: null, frame.Path, value: Text(id))));
    }

    internal override TreeValue ReadImage(DecodeContext context, int start, int end, ImageFrame frame)
    {
        if (end - start != 1)
        {
            throw Mismatch(context, start, frame.Path, message: $"A unit selection takes {end - start} bytes, not 1.");
        }

        int mask = context.Data[start];
        IReadOnlyList<long> offered = OfferedIds(frame.Parent, frame.OwnerClass);
        bool isAll = mask == byte.MaxValue;
        UnitSelectionNode selection = new(isAll, items: isAll ? offered : Decode(mask, offered: offered, (code, message, id) => context.Fail(code, message, offset: start, frame.Path, value: Text(id))));
        Check(selection, offered: offered, (code, message, id) => context.Fail(code, message, offset: start, frame.Path, value: Text(id)));
        return selection;
    }

    internal override JsonValue? WriteTree(TreeValue value, DocumentSite site)
    {
        UnitSelectionNode selection = Selection(value, site.Parent, site.OwnerClass, (code, message, id) => site.Fail(code, message, value: Text(id)));
        if (selection.IsAll)
        {
            return null;
        }

        Check(selection, offered: OfferedIds(site.Parent, site.OwnerClass), (code, message, id) => site.Fail(code, message, value: Text(id)));
        JsonArray result = new();
        result.Items.AddRange(selection.Items.Select(id => new JsonInteger(id)));
        return result;
    }

    internal override TreeValue? ReadTree(JsonValue value, DocumentSite site)
    {
        if (value is not JsonArray array)
        {
            throw site.Mismatch($"{site.MemberName ?? "The selection"} is a list of unit ids.", at: value);
        }

        List<long> selected = [];
        foreach (JsonValue item in array.Items)
        {
            if (item is not JsonInteger id)
            {
                throw site.Mismatch($"{site.MemberName ?? "The selection"} holds unit ids.", at: item);
            }

            selected.Add(id.Value);
        }

        UnitSelectionNode selection = new(isAll: false, items: selected);
        Check(selection, offered: OfferedIds(site.Parent, site.OwnerClass), (code, message, id) => site.Fail(code, message, value: Text(id)));
        return selection;
    }

    private static UnitSelectionNode Selection(TreeValue value, ObjectNode? parent, SchemaClass? ownerClass, Func<string, string, long, ConversionException> reject) => value switch
    {
        UnitSelectionNode selection => selection,
        IntegerNode mask when mask.Value is >= 0 and <= byte.MaxValue => new UnitSelectionNode(mask.Value == byte.MaxValue, items: mask.Value == byte.MaxValue ? OfferedIds(parent, ownerClass) : Decode((int)mask.Value, offered: OfferedIds(parent, ownerClass), reject)),
        _ => throw new InvalidOperationException("A unit selection has the wrong tree type."),
    };

    private static int Mask(UnitSelectionNode selection, IReadOnlyList<long> offered, Func<string, string, long, ConversionException> reject)
    {
        if (selection.IsAll)
        {
            return byte.MaxValue;
        }

        int mask = 0;
        int previousIndex = -1;
        foreach (long id in selection.Items)
        {
            int index = IndexOfId(offered, sought: id, after: previousIndex);
            if (index <= previousIndex)
            {
                throw reject(index < 0 ? Codes.Reference : Codes.Duplicate, "A selected unit id is absent, duplicated or out of army order.", id);
            }

            mask |= 1 << index;
            previousIndex = index;
        }

        return mask;
    }

    private static List<long> Decode(int mask, IReadOnlyList<long> offered, Func<string, string, long, ConversionException> reject)
    {
        if (offered.Count < 8 && (mask & ~((1 << offered.Count) - 1)) != 0)
        {
            throw reject(Codes.Range, "The selection names a slot outside the offered units.", mask);
        }

        List<long> selected = [];
        for (int i = 0; i < offered.Count; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                selected.Add(offered[i]);
            }
        }

        return selected;
    }

    private static void Check(UnitSelectionNode selection, IReadOnlyList<long> offered, Func<string, string, long, ConversionException> reject)
    {
        int previousIndex = -1;
        for (int i = 0; i < selection.Items.Count; i++)
        {
            long id = selection.Items[i];
            int index = IndexOfId(offered, sought: id, after: previousIndex);
            if (index < 0)
            {
                throw reject(Codes.Reference, "A selected unit id is absent from the offered units.", id);
            }

            if (index <= previousIndex)
            {
                throw reject(Codes.Duplicate, "Selected unit ids are duplicated or out of army order.", id);
            }

            previousIndex = index;
        }
    }

    private static IReadOnlyList<long> OfferedIds(ObjectNode? parent, SchemaClass? ownerClass)
    {
        if (ownerClass?.InheritsFrom("JoinEventLog") == true)
        {
            return parent?.Find("UnitIds") switch
            {
                null => [],
                DefaultListNode list => list.Items,
                _ => throw new InvalidOperationException("The join log has no offered unit ids."),
            };
        }

        if (ownerClass?.Name == "ArmyInfoEventLog")
        {
            ObjectNode? view = parent?.Find("ArmyView") as ObjectNode;
            return view?.Find("Children") switch
            {
                null => [],
                ChildListNode list => list.Children.Select(UnitId).ToArray(),
                _ => throw new InvalidOperationException("The army-info log has no copied units."),
            };
        }

        throw new InvalidOperationException($"Class {ownerClass?.Name ?? "<unknown>"} has no unit-selection source.");
    }

    private static long UnitId(ObjectNode unit) => unit.Find("UnitId") switch
    {
        IntegerNode id => id.Value,
        ReferenceNode id => id.Key,
        _ => throw new InvalidOperationException("A copied unit has no unit id."),
    };

    private static int IndexOfId(IReadOnlyList<long> ids, long sought, int after)
    {
        for (int i = after + 1; i < ids.Count; i++)
        {
            if (ids[i] == sought)
            {
                return i;
            }
        }

        return -1;
    }
}

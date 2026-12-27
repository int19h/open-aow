using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

// PE-3-c: the classes of Game/World and Game/Draw whose instances the installed corpus does not
// prove, and both sides of each branch that depends on game state.
public sealed partial class PersistEquivalenceTests
{
    // Every case of the production order mapping and a key no case registers. The document names
    // the case the stored kind selects, and both loads give the same order.
    [Theory]
    [InlineData(1, 3, 2)]
    [InlineData(2, 5, 0)]
    [InlineData(10, 4, 0)]
    [InlineData(11, 0, 0)]
    [InlineData(12, 0, 0)]
    [InlineData(13, 2, 0)]
    [InlineData(14, 0, 0)]
    [InlineData(99, 7, 1)]
    public void AProductionItemStoresItsCaseOnBothPaths(int kind, int parameter, int groupId)
    {
        ProductionOrder order = ProductionOrder.FromFields(kind, parameter, groupId);
        ProductionItem item = new(null) { Holder = EngineFixture.Engine, Order = order };
        JsonObject document = DocumentBackend.Write(TreeWriter.Write(item, Factory), classValue: s_schema.Get("ProductionItem"), s_schema, engine: "game");
        _ = Assert.IsType<JsonString>(document["$case"]);
        Check("ProductionItem", item);
        using ProductionItem loaded = new(null) { Holder = EngineFixture.Engine };
        TreeReader.Read(DocumentBackend.Read(document, classValue: s_schema.Get("ProductionItem"), s_schema, engine: "game"), objectValue: loaded, Factory);
        Assert.Equal(order, loaded.Order);
    }

    // A case drops a stored field it does not keep: the kind writes back what FromFields keeps,
    // on both loads.
    [Fact]
    public void AProductionItemDropsAFieldItsCaseDoesNotKeepOnBothLoads()
    {
        SchemaClass classValue = s_schema.Get("ProductionItem");
        byte[] image = PilotImage.Encode(new JsonObject().Add("$case", new JsonString("Unknown")).Add("Kind", new JsonInteger(99))
            .Add("Parameter", new JsonInteger(6)).Add("Group", new JsonString("AIGroup[3]")), className: "ProductionItem");
        using ProductionItem viaReadWrite = new(null) { Holder = EngineFixture.Engine };
        using ProductionItem viaPersist = new(null) { Holder = EngineFixture.Engine };
        Load(viaReadWrite, image);
        TreeReader.Read(OriginalBackend.Read(image, classValue, s_schema, engine: "game"), objectValue: viaPersist, Factory);
        Assert.Equal(viaReadWrite.Order, viaPersist.Order);
        EqualBytes(Image(viaReadWrite), Image(viaPersist), label: "ProductionItem unknown kind");
    }

    [Fact]
    public void AProductionQueueWithItemsMatchesTheConverter()
    {
        ProductionQueue queue = new(null) { Holder = EngineFixture.Engine };
        new ProductionItem(null) { Holder = EngineFixture.Engine, Order = ProductionOrder.FromFields(1, parameter: 4, groupId: 2) }.SetOwner(queue);
        new ProductionItem(null) { Holder = EngineFixture.Engine, Order = ProductionOrder.FromFields(12, parameter: 0, groupId: 0) }.SetOwner(queue);
        Check("ProductionQueue", queue);
    }

    // MapContainer.ReadWrite makes its owner's map hold the container on a load, so the container
    // loads into a map on both paths.
    [Fact]
    public void AMapContainerLoadsIntoItsMapOnBothPaths()
    {
        WithDestroyingMap(map =>
        {
            SchemaClass classValue = s_schema.Get("MapContainer");
            using MapContainer source = new(map) { Holder = EngineFixture.Engine };
            byte[] image = Image(source);
            ObjectNode tree = TreeWriter.Write(source, Factory);
            ProjectedMembers.Omit(tree, classValue, s_schema);
            EqualJson(PilotImage.Decode(image, className: "MapContainer"), DocumentBackend.Write(tree, classValue, s_schema, engine: "game"), label: "MapContainer write");
            EqualBytes(image, OriginalBackend.Write(tree, classValue, s_schema, engine: "game"), label: "MapContainer original");
            using MapContainer viaReadWrite = new(map) { Holder = EngineFixture.Engine };
            Load(viaReadWrite, image);
            Assert.Same(viaReadWrite, map.MapContainer);
            using MapContainer viaPersist = new(map) { Holder = EngineFixture.Engine };
            TreeReader.Read(OriginalBackend.Read(image, classValue, s_schema, engine: "game"), objectValue: viaPersist, Factory);
            Assert.Same(viaPersist, map.MapContainer);
            EqualBytes(Image(viaReadWrite), Image(viaPersist), label: "MapContainer read");
            map.MapContainer = null;
        });
    }

    // The original map's children are the selection, four visibility lists and the timer, so its
    // map container stores at slot 6. The timer is gone (PE-3-i part 2): the live list holds the
    // container at index 5 with no placeholder, and both backends still store and read it at slot
    // 6, which loads back at index 5.
    [Fact]
    public void AMapStoresItsContainerAtTheOriginalSlotSix()
    {
        using GameMap map = new(null) { Holder = EngineFixture.Engine };
        MapContainer container = new(map) { Holder = EngineFixture.Engine };
        Assert.Equal(6, map.Count);
        Assert.Same(container, map.GetChild(5));
        SchemaClass classValue = s_schema.Get("GameMap");
        ObjectNode tree = TreeWriter.Write(map, Factory);
        ProjectedMembers.Omit(tree, classValue, s_schema);
        Assert.Equal([6], ChildSlots(tree));
        ObjectNode read = OriginalBackend.Read(OriginalBackend.Write(tree, classValue, s_schema, engine: "game"), classValue: classValue, schema: s_schema, engine: "game");
        Assert.Equal([6], ChildSlots(read));
        Assert.Equal([6], ChildSlots(DocumentBackend.Read(DocumentBackend.Write(tree, classValue, s_schema, engine: "game"), classValue, s_schema, engine: "game")));
        using GameMap loaded = new(null) { Holder = EngineFixture.Engine };
        TreeReader.Read(read, objectValue: loaded, Factory);
        Assert.Equal(6, loaded.Count);
        _ = Assert.IsType<MapContainer>(loaded.GetChild(5));
        Assert.Same(loaded.GetChild(5), loaded.MapContainer);
        Assert.True(tree.ValueEquals(TreeWriter.Write(loaded, Factory)));
    }

    private static List<int> ChildSlots(ObjectNode tree)
        => [.. tree.Members.Where(member => member.Name == "Children").SelectMany(member => ((ChildListNode)member.Value).Children).Select(child => child.Slot ?? -1)];

    // Sign.ReadWrite stores TextSeen only when a map is current and is not a network map. A
    // network map's write leaves it out, and both loads leave a stored one unread.
    [Fact]
    public void ASignOnANetworkMapLeavesItsTextSeenOnBothPaths()
    {
        WithDestroyingMap(map =>
        {
            SchemaClass classValue = s_schema.Get("Sign");
            using Sign source = new(null) { Holder = EngineFixture.Engine };
            _ = source.Text.Add("Welcome");
            source.SetTextSeen(PlayerId.FromOriginal(2), seen: true);
            byte[] local = Image(source);
            Assert.NotNull(DocumentBackend.Write(TreeWriter.Write(source, Factory), classValue, s_schema, engine: "game").Find("TextSeen"));
            map.ConnectionType = PlayerConnectionType.Network;
            byte[] network = Image(source);
            ObjectNode tree = TreeWriter.Write(source, Factory);
            Assert.Null(DocumentBackend.Write(tree, classValue, s_schema, engine: "game").Find("TextSeen"));
            EqualBytes(network, OriginalBackend.Write(tree, classValue, s_schema, engine: "game"), label: "Sign network write");
            using Sign viaReadWrite = new(null) { Holder = EngineFixture.Engine };
            using Sign viaPersist = new(null) { Holder = EngineFixture.Engine };
            _ = AlikeOutcome(() => Load(viaReadWrite, image: local), viaPersist: () => TreeReader.Read(OriginalBackend.Read(local, classValue, s_schema, engine: "game"), objectValue: viaPersist, Factory), label: "Sign network load");
            Assert.False(viaPersist.HasSeenText(PlayerId.FromOriginal(2)));
            Assert.Equal(viaReadWrite.HasSeenText(PlayerId.FromOriginal(2)), actual: viaPersist.HasSeenText(PlayerId.FromOriginal(2)));
        });
    }

    // The game's loads take the stored bits and the stored count, for each of the three stored bit
    // lists (issue 396, deviations.md). SetCapacity still rounds the capacity. A later Put in play
    // still raises the count. The bits past the stored ones keep the default. An emulated load
    // raises the count and takes the bytes the image holds after the list. The document of the
    // same tree loads alike.
    [Theory]
    [InlineData("Sign", "TextSeen")]
    [InlineData("PlayerStructure", "VictoryLocations")]
    [InlineData("Player", "AIValidAttackPlayers")]
    public void TheGamesLoadTakesOnlyTheStoredBits(string className, string member)
    {
        SchemaClass classValue = s_schema.Get(className);
        BitListProbe source = new(member);
        source.List.SetGrowing(1, value: true, fill: false);
        Assert.Equal(2, source.List.Count);
        byte[] stored = OriginalBackend.Write(TreeWriter.Write(source, Factory), classValue, s_schema, engine: "game");
        ObjectNode tree = ReadPrefix([.. stored, 0x03, 0x00, 0x1F, 0x00], end: stored.Length, classValue: classValue);
        Assert.False(Factory.EmulateOriginalBugs);
        BitListProbe fromImage = new(member);
        TreeReader.Read(tree, objectValue: fromImage, Factory);
        Assert.Equal(2, fromImage.List.Count);
        Assert.Equal([1], SetBits(fromImage.List));
        fromImage.List.SetGrowing(31, value: true, fill: false);
        Assert.Equal(32, fromImage.List.Count);
        BitListProbe fromDocument = new(member);
        TreeReader.Read(DocumentBackend.Read(DocumentBackend.Write(tree, classValue, s_schema, engine: "game"), classValue, s_schema, engine: "game"), objectValue: fromDocument, Factory);
        Assert.Equal(2, fromDocument.List.Count);
        Assert.Equal([1], SetBits(fromDocument.List));
        BitListProbe emulated = new(member);
        TreeReader.Read(tree, objectValue: emulated, factory: EmulatingFactory);
        Assert.Equal(32, emulated.List.Count);
        Assert.Equal([1, 8, 9, 24, 25, 26, 27, 28], SetBits(emulated.List));
    }

    // Issue 396: TBitList.LoadFromStream raises a stored count to its capacity, a multiple of 32,
    // and reads the bit bytes of the raised count, so a list whose count does not fill 32 bits
    // takes the bytes the stream holds after it (Engine.pas 4743 to 4789). The Northern Trade
    // Route sign of the user's cmp12 save stores TextSeen with count 2 and bit 1, as the first Put
    // on an empty list leaves it, and the map fields after it store 03 00 1F. The original load
    // takes those bytes as bits 8, 9 and 24 to 28. The port fixes that bug (deviations.md), and a
    // load that emulates it, as the hosts that compare with the original run, takes them from the
    // image. The document of that tree stores the count and bit the image stores. The probe moves
    // the sign's TextSeen as Sign.PersistFields does, without the map object resource a sign's
    // load links.
    [Fact]
    public void ASignLoadThatEmulatesTheOriginalTakesTheBytesPastItsStoredTextSeen()
    {
        SchemaClass classValue = s_schema.Get("Sign");
        TextSeenProbe source = new();
        source.TextSeen.SetGrowing(1, value: true, fill: false);
        Assert.Equal(2, source.TextSeen.Count);
        byte[] sign = OriginalBackend.Write(TreeWriter.Write(source, Factory), classValue, s_schema, engine: "game");
        byte[] image = [.. sign, 0x03, 0x00, 0x1F, 0x00];
        ObjectNode tree = ReadPrefix(image, end: sign.Length, classValue: classValue);
        Assert.Equal([0x03, 0x00, 0x1F], ((BitListNode)tree.Find("TextSeen")!).ReadPast!.Value.ToArray());
        TextSeenProbe loaded = new();
        TreeReader.Read(tree, objectValue: loaded, factory: EmulatingFactory);
        Assert.Equal(32, loaded.TextSeen.Count);
        Assert.Equal([1, 8, 9, 24, 25, 26, 27, 28], SetBits(loaded.TextSeen));
        JsonObject document = DocumentBackend.Write(tree, classValue, s_schema, engine: "game");
        Assert.Equal("""{"Kind":"Surface.Hex.Desert.1","TextSeen":["Player[1]"],"$original":{"TextSeen":{"count":2}}}""", CompactJson(document));
        // A save stores the raised count and the bits the load took, as the original's save does.
        BitListNode saved = (BitListNode)TreeWriter.Write(loaded, Factory).Find("TextSeen")!;
        Assert.Equal(32, saved.Count);
        Assert.Equal([1, 8, 9, 24, 25, 26, 27, 28], saved.Indices);

        // At the end of the stream the read takes the bytes there are, and the rest of the bits
        // keep the default SetCapacity put there.
        TextSeenProbe shortLoaded = new();
        TreeReader.Read(ReadPrefix([.. sign, 0x03], end: sign.Length, classValue: classValue), objectValue: shortLoaded, factory: EmulatingFactory);
        Assert.Equal(32, shortLoaded.TextSeen.Count);
        Assert.Equal([1, 8, 9], SetBits(shortLoaded.TextSeen));

        // A list that ends the image reads no byte, and the raised count keeps the default.
        ObjectNode endTree = ReadPrefix(sign, end: sign.Length, classValue: classValue);
        Assert.True(((BitListNode)endTree.Find("TextSeen")!).ReadPast!.Value.IsEmpty);
        TextSeenProbe endLoaded = new();
        TreeReader.Read(endTree, objectValue: endLoaded, factory: EmulatingFactory);
        Assert.Equal(32, endLoaded.TextSeen.Count);
        Assert.Equal([1], SetBits(endLoaded.TextSeen));

        // A document carries no image, so its load leaves the bits past the stored ones at the default.
        // Only the owner rebuild of Player.AIValidAttackPlayers emulates a document load.
        TextSeenProbe fromDocument = new();
        TreeReader.Read(DocumentBackend.Read(document, classValue, s_schema, engine: "game"), objectValue: fromDocument, factory: EmulatingFactory);
        Assert.Equal(32, fromDocument.TextSeen.Count);
        Assert.Equal([1], SetBits(fromDocument.TextSeen));
    }

    // A count that fills its 32-bit words reads no byte past the stored bits, also when the load
    // emulates the original.
    [Fact]
    public void AFullBitListReadsNoBytePastItsStoredBits()
    {
        SchemaClass classValue = s_schema.Get("Sign");
        TextSeenProbe source = new();
        source.TextSeen.SetGrowing(1, value: true, fill: false);
        source.TextSeen.SetGrowing(31, value: false, fill: false);
        byte[] sign = OriginalBackend.Write(TreeWriter.Write(source, Factory), classValue, s_schema, engine: "game");
        ObjectNode tree = ReadPrefix([.. sign, 0x03, 0x00, 0x1F, 0x00], end: sign.Length, classValue: classValue);
        Assert.True(((BitListNode)tree.Find("TextSeen")!).ReadPast!.Value.IsEmpty);
        TextSeenProbe loaded = new();
        TreeReader.Read(tree, objectValue: loaded, factory: EmulatingFactory);
        Assert.Equal(32, loaded.TextSeen.Count);
        Assert.Equal([1], SetBits(loaded.TextSeen));
    }

    // A stored default other than 0 is read as false. The tail bits of that byte stay in the image,
    // and the bits the capacity raise adds past the stored bytes stay false. A save writes 0.
    [Fact]
    public void AStoredDefaultOtherThanZeroIsReadAsFalse()
    {
        ObjectNode tree = new(className: null, slot: null);
        tree.Add("TextSeen", new BitListNode(defaultValue: 1, count: 2, indices: [1]));
        BitListProbe loaded = new(name: "TextSeen");
        TreeReader.Read(tree, objectValue: loaded, factory: EmulatingFactory);
        Assert.Equal(32, loaded.List.Count);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], SetBits(loaded.List));
        BitListNode saved = (BitListNode)TreeWriter.Write(loaded, Factory).Find("TextSeen")!;
        Assert.Equal(0, saved.Default);
        Assert.Equal(32, saved.Count);
    }

    // TBitList.LoadFromStream raises a stored count to the next multiple of 32 and reads that many
    // bit bytes (Engine.pas SetCapacity and LoadFromStream). The original probe filled 64 bytes with
    // A5 and recorded the raised count, the capacity and the stream position for 1, 3, 31, 32 and 33
    // (Engine.TBitList.Load_count, Load_capacity and Load_position). The capacity equals the raised
    // count. The position is 5 plus the raised byte count, and the save that follows writes that same
    // size and that count (Save_size and Save_count). Counts 2 and 13 stay in the tests above. The
    // stored image keeps the default in the tail of its last byte. The bytes past that image are A5.
    [Theory]
    [InlineData(1, 32, 9)]
    [InlineData(3, 32, 9)]
    [InlineData(31, 32, 9)]
    [InlineData(32, 32, 9)]
    [InlineData(33, 64, 13)]
    public void ABitListLoadRaisesTheCountToTheNext32(int count, int raised, int position)
    {
        SchemaClass classValue = s_schema.Get("Sign");
        TextSeenProbe source = new();
        for (int index = 0; index < count; index++)
        {
            bool set = (0xA5 & (1 << (index & 7))) != 0;
            if (set || index == count - 1)
            {
                source.TextSeen.SetGrowing(index, value: set, fill: false);
            }
        }

        Assert.Equal(count, source.TextSeen.Count);
        byte[] sign = OriginalBackend.Write(TreeWriter.Write(source, Factory), classValue, s_schema, engine: "game");
        byte[] filler = [0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5];
        ObjectNode tree = ReadPrefix([.. sign, .. filler], end: sign.Length, classValue: classValue);
        int storedBytes = (count + 7) >> 3;
        int raisedBytes = raised >> 3;
        Assert.Equal(position, 5 + raisedBytes);
        byte[] past = ((BitListNode)tree.Find("TextSeen")!).ReadPast!.Value.ToArray();
        Assert.Equal(raisedBytes - storedBytes, past.Length);
        Assert.All(past, value => Assert.Equal(0xA5, value));
        TextSeenProbe loaded = new();
        TreeReader.Read(tree, objectValue: loaded, factory: EmulatingFactory);
        Assert.Equal(raised, loaded.TextSeen.Count);
        Assert.Equal(RaisedA5(count, raised: raised), SetBits(loaded.TextSeen));
        BitListNode saved = (BitListNode)TreeWriter.Write(loaded, Factory).Find("TextSeen")!;
        Assert.Equal(raised, saved.Count);
        Assert.Equal(position, 5 + ((saved.Count + 7) >> 3));
        Assert.Equal(RaisedA5(count, raised: raised), saved.Indices);
    }

    // The bits an emulated load keeps from an A5 fill. The tail of the last stored byte stays the
    // default, and each byte past the stored image is A5.
    private static List<int> RaisedA5(int count, int raised)
    {
        int storedBytes = (count + 7) >> 3;
        byte[] buffer = new byte[raised >> 3];
        for (int index = 0; index < storedBytes; index++)
        {
            buffer[index] = 0xA5;
        }

        int used = count & 7;
        if (used != 0)
        {
            buffer[storedBytes - 1] &= (byte)((1 << used) - 1);
        }

        for (int index = storedBytes; index < buffer.Length; index++)
        {
            buffer[index] = 0xA5;
        }

        List<int> indices = [];
        for (int index = 0; index < raised; index++)
        {
            if ((buffer[index >> 3] & (1 << (index & 7))) != 0)
            {
                indices.Add(index);
            }
        }

        return indices;
    }

    // A load that emulates the original's bugs, as the hosts that compare with the original run.
    private static EnginePersistableFactory EmulatingFactory => field ??= new(EngineFixture.Engine) { EmulateOriginalBugs = true };

    // One stored bit list, as its owner's PersistFields moves it.
    private sealed class BitListProbe(string name) : IPersistable
    {
        public List<bool> List { get; } = [];

        public void Persist(IPersister persister) => _ = PersistSupport.BitList(persister, name: name, list: List);
    }

    // The sign's TextSeen as Sign.PersistFields moves it.
    private sealed class TextSeenProbe : IPersistable
    {
        public List<bool> TextSeen { get; } = [];

        public void Persist(IPersister persister) => _ = PersistSupport.BitList(persister, name: "TextSeen", list: TextSeen);
    }

    private static List<int> SetBits(List<bool> list)
    {
        List<int> indices = [];
        for (int index = 0; index < list.Count; index++)
        {
            if (list[index])
            {
                indices.Add(index);
            }
        }

        return indices;
    }

    // The object image that ends at an offset of a longer image, as a load reads it from a stream.
    private static ObjectNode ReadPrefix(byte[] image, int end, SchemaClass classValue)
        => ImageTree.Read(new DecodeContext(image, schema: s_schema, engine: "game", profile: "game", file: null, limits: FormatLimits.Default), start: 0, end: end, classValue: classValue);

    private static string CompactJson(JsonValue value)
        => System.Text.Encoding.UTF8.GetString(JsonWriter.ToUtf8(value)).Replace(" ", "", comparisonType: StringComparison.Ordinal).Replace("\n", "", comparisonType: StringComparison.Ordinal);

    // PE-3-i part 2: the world classes have no ReadWrite, so the translate stream visits them
    // through their tree methods and visits what the original ReadWrite visited under its mode
    // (read, text only, translate). A text item's lines but not its name, a sign's lines and not its
    // resource, a structure resource's name and description but not its sound, and a map level's
    // fields with their stored sprites. A map visits its name, author and description, leaves its
    // songs out and keeps its modified flag, where a save resets it.
    [Fact]
    public void TheTranslateStreamVisitsTheWorldStringsTheOriginalReadWriteVisited()
    {
        WithDestroyingMap(map =>
        {
            Dictionary<string, string> dictionary = new()
            {
                ["Welcome"] = "Willkommen",
                ["Intro"] = "Einleitung",
                ["Beware"] = "Vorsicht",
                ["Tower"] = "Turm",
                ["bell.wav"] = "glocke.wav",
                ["A tall tower"] = "Ein hoher Turm",
            };
            using TextControl texts = new(null!) { Holder = EngineFixture.Engine };
            TextControlItem item = new(null!) { Holder = EngineFixture.Engine, Id = 3, Name = "Intro" };
            _ = item.Text.Add("Welcome");
            item.SetOwner(texts);
            using (DictionaryStream stream = new(dictionary))
            {
                stream.Object(texts, id: 0);
                Assert.Equal(["lines 1"], stream.Visited);
                Assert.Equal(["TextControl", "TextControlItem"], stream.Objects);
            }
            Assert.Equal("Willkommen", item.Text[0]);
            Assert.Equal("Intro", item.Name);

            using Sign sign = new(null!) { Holder = EngineFixture.Engine };
            _ = sign.Text.Add("Beware");
            using (DictionaryStream stream = new(dictionary))
            {
                stream.Object(sign, id: 0);
                Assert.Equal(["lines 1"], stream.Visited);
            }
            Assert.Equal("Vorsicht", sign.Text[0]);

            using StructureResource resource = new(null!) { Holder = EngineFixture.Engine };
            _ = resource.Description.Add("A tall tower");
            typeof(StructureResource).GetProperty(nameof(StructureResource.SelectSfx))!.SetValue(resource, value: "bell.wav");
            using (DictionaryStream stream = new(dictionary))
            {
                stream.Object(resource, id: 0);
                Assert.Contains("lines 1", collection: stream.Visited);
                Assert.DoesNotContain("bell.wav", collection: stream.Visited);
            }
            Assert.Equal("Ein hoher Turm", resource.Description[0]);
            Assert.Equal("bell.wav", resource.SelectSfx);

            using MapLevel level = new(null!) { Holder = EngineFixture.Engine };
            level.CreateMapFieldList(width: 1, height: 1);
            MapField field = level.GetField(0, 0);
            Sign post = new(null!) { Holder = EngineFixture.Engine };
            _ = post.Text.Add("Beware");
            // A sign's show priority reads its resource, which the fixture does not load, so the
            // sprite goes into the field's list directly.
            post.SetOwnerWithoutNotify(field);
            field.HexSpriteList = [post];
            field.StoredCount = 1;
            using (DictionaryStream stream = new(dictionary))
            {
                stream.Object(level, id: 0);
                Assert.Equal(["lines 1"], stream.Visited);
                Assert.Equal(["MapLevel", "MapField", "Sign"], stream.Objects);
            }
            Assert.Equal("Vorsicht", post.Text[0]);

            map.MapName = "Tower";
            _ = map.Description.Add("Welcome");
            map.SetModified();
            using (DictionaryStream stream = new(dictionary))
            {
                stream.Object(map, id: 0);
                Assert.Contains("Tower", collection: stream.Visited);
                Assert.Contains("TextControl", collection: stream.Objects);
                Assert.DoesNotContain("StartupSongList", collection: stream.Objects);
                Assert.DoesNotContain("SongList", collection: stream.Objects);
            }
            Assert.Equal("Turm", map.MapName);
            Assert.Equal("Willkommen", map.Description[0]);
            Assert.True(map.Status.Contains(HexSpriteMapStatuses.Modified));
        });
    }

    // Every class of Game/World and Game/Draw on the tree, blank: the tree write matches the
    // converter's document and the stream image, and a load of that image ends alike on both
    // paths, with the same state or the same error. A hexagon sprite's load needs its resource in
    // the game set, which the fixture does not hold, so both loads refuse it with the same message.
    // An item sprite with no item removes itself when its item list changes, so it gets one item.
    [Theory]
    [MemberData(nameof(WorldClasses))]
    public void AWorldClassWritesAndLoadsAlikeOnBothPaths(string className)
    {
        WithDestroyingMap(destroyingMap =>
        {
            SchemaClass classValue = s_schema.Get(className);
            EngineObject source = Blank(className);
            EngineObject? viaReadWrite = null;
            EngineObject? viaPersist = null;
            try
            {
                if (source is ItemHexSprite sprite)
                {
                    PlainItem(itemId: 3, name: "Ring").SetOwner(sprite.Items);
                }

                byte[]? image = null;
                ObjectNode? tree = null;
                _ = AlikeOutcome(() => image = Image(source), viaPersist: () => tree = TreeWriter.Write(source, Factory), label: $"{className} write");
                if (image is null || tree is null)
                {
                    return;
                }

                ProjectedMembers.Omit(tree, classValue, s_schema);
                EqualJson(PilotImage.Decode(image, className), DocumentBackend.Write(tree, classValue, s_schema, engine: "game"), label: $"{className} write");
                EqualBytes(image, OriginalBackend.Write(tree, classValue, s_schema, engine: "game"), label: $"{className} original");
                EngineObject stream = viaReadWrite = Blank(className);
                EngineObject persisted = viaPersist = Blank(className);
                bool loaded = AlikeOutcome(() => Load(stream, image), viaPersist: () => TreeReader.Read(OriginalBackend.Read(image, classValue, s_schema, engine: "game"), objectValue: persisted, Factory), label: $"{className} load");
                if (loaded)
                {
                    EqualBytes(Image(stream), Image(persisted), label: $"{className} read");
                }
            }
            finally
            {
                Discard(viaPersist);
                Discard(viaReadWrite);
                Discard(source);
            }
        });
    }

    // A combat sprite's Deactivate reads the combat map and its battle, which the fixture does not
    // have, so its disposal fails after the comparison is done. The comparison does not depend on it.
    private static void Discard(EngineObject? objectValue)
    {
        try
        {
            objectValue?.Dispose();
        }
        catch (NullReferenceException)
        {
        }
    }

    // The maps, the game set and the map container have tests of their own or need state the
    // fixture does not give a blank instance. A map level and its fields are proved on the direct
    // path by the corpus and by the constructed level of PE-2c-4. A dynamic isometric hexagon and
    // the flag control are created only with their owner, and neither declares a storage method.
    private static readonly HashSet<string> s_worldExceptions =
        ["GameMap", "StrategicMap", "CombatMap", "GamePack", "MapContainer", "MapLevel", "CombatMapLevel", "MapField", "DynamicIsometricHex", "FlagControl"];

    public static TheoryData<string> WorldClasses()
    {
        SortedSet<string> names = [with(StringComparer.Ordinal)];
        foreach (EngineClass? engineClass in EngineClass.All)
        {
            Type type = engineClass.Type;
            if (type.Assembly != typeof(GamePack).Assembly || type.IsAbstract)
            {
                continue;
            }

            if (type.Namespace is not { } space || !(space.StartsWith("Aow.Game.World", comparisonType: StringComparison.Ordinal) || space.StartsWith("Aow.Game.Draw", comparisonType: StringComparison.Ordinal)))
            {
                continue;
            }

            if (EngineObject.TreePersistenceRefusal(type) is not null || s_worldExceptions.Contains(engineClass.StorageKey))
            {
                continue;
            }

            if (FormatSchema.Current.Find(engineClass.StorageKey) is null)
            {
                continue;
            }

            _ = names.Add(engineClass.StorageKey);
        }
        TheoryData<string> data = [.. names];

        return data;
    }

    // Runs both sides and requires the same outcome: both finish, or both throw the same error
    // type with the same message. True when both finish.
    private static bool AlikeOutcome(Action viaReadWrite, Action viaPersist, string label)
    {
        Exception? streamError = Record.Exception(viaReadWrite);
        Exception? treeError = Record.Exception(viaPersist);
        Assert.True(streamError?.GetType() == treeError?.GetType(),
            userMessage: $"{label}: ReadWrite {streamError?.GetType().Name ?? "finished"}, the tree {treeError?.GetType().Name ?? "finished"}. {treeError ?? streamError}");
        Assert.Equal(streamError?.Message, treeError?.Message);
        return streamError is null;
    }
}

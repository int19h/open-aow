using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class PlayerSetPersistTests
{
    private static readonly FormatSchema s_schema = FormatSchema.Current;

    [Fact]
    public void FlagEventMasksRoundTrip()
    {
        WithMap(() =>
        {
            // A load links resource 0. The fixture pack has no flag resource, so the case adds one.
            MapObjectResourceList list = EngineFixture.Engine.GamePack.MapObjectResourceList;
            FlagEventResource resource = new(null) { Holder = EngineFixture.Engine, ResourceId = 0 };
            _ = list.AddChild(resource);
            try
            {
                RoundTrip("FlagEvent", seats: [], stored: 0, member: "TriggerPlayers");
                RoundTrip("FlagEvent", seats: [1], stored: 1, member: "TriggerPlayers");
                RoundTrip("FlagEvent", seats: [8], stored: 1 << 7, member: "TriggerPlayers");
                RoundTrip("FlagEvent", seats: [32], stored: 1 << 31, member: "TriggerPlayers");
                RoundTrip("FlagEvent", seats: [31], stored: 1 << 30, member: "TriggerPlayers");
            }
            finally
            {
                _ = list.RemoveChild(resource);
                resource.Dispose();
            }
        });
    }

    [Fact]
    public void ArmyViewMasksRoundTrip()
    {
        WithMap(() =>
        {
            for (int slot = 0; slot < 8; slot++)
            {
                RoundTrip("ArmyView", seats: [], stored: 0, member: "UnitConcealment", slot: slot);
                RoundTrip("ArmyView", seats: [1], stored: 1, member: "UnitConcealment", slot: slot);
                RoundTrip("ArmyView", seats: [8], stored: 1 << 7, member: "UnitConcealment", slot: slot);
                RoundTrip("ArmyView", seats: [16], stored: 1 << 15, member: "UnitConcealment", slot: slot);
                RoundTrip("ArmyView", seats: [15], stored: 1 << 14, member: "UnitConcealment", slot: slot);
            }

            RoundTrip("ArmyView", seats: [], stored: 0, member: "ConcealedForPlayers");
            RoundTrip("ArmyView", seats: [1], stored: 1, member: "ConcealedForPlayers");
            RoundTrip("ArmyView", seats: [8], stored: 1 << 7, member: "ConcealedForPlayers");
            RoundTrip("ArmyView", seats: [16], stored: 1 << 15, member: "ConcealedForPlayers");
            RoundTrip("ArmyView", seats: [15], stored: 1 << 14, member: "ConcealedForPlayers");
        });
    }

    [Fact]
    public void APlayerOutsideTheMaskLeavesTheSetUnchanged()
    {
        WithMap(() =>
        {
            using FlagEvent flag = new(null) { Holder = EngineFixture.Engine };
            flag.SetTriggerPlayer(PlayerId.FromInt32(32), isTriggerPlayer: true);
            flag.SetTriggerPlayer(player: null, isTriggerPlayer: false);
            flag.SetTriggerPlayer(PlayerId.Independent, isTriggerPlayer: false);
            flag.SetTriggerPlayer(new PlayerId(-1), isTriggerPlayer: false);
            Assert.True(flag.GetTriggerPlayer(PlayerId.FromInt32(32)));
            Assert.False(flag.GetTriggerPlayer(player: null));
            Assert.False(flag.GetTriggerPlayer(PlayerId.Independent));

            using ArmyView view = new(null) { Holder = EngineFixture.Engine };
            view.SetUnitConcealedForPlayer(index: 2, player: PlayerId.FromInt32(16), value: true);
            view.SetUnitConcealedForPlayer(index: 2, player: null, value: false);
            view.SetUnitConcealedForPlayer(index: 2, player: PlayerId.FromInt32(17), value: true);
            Assert.True(view.GetUnitConcealedForPlayer(2, player: PlayerId.FromInt32(16)));
            Assert.False(view.GetUnitConcealedForPlayer(2, player: null));
            Assert.False(view.GetUnitConcealedForPlayer(2, player: PlayerId.FromInt32(17)));
            Assert.Equal([16], view.UnitConcealment[2].Select(player => (int)player.Value));
        });
    }

    [Fact]
    public void ACopyKeepsItsOwnPlayerSet()
    {
        WithMap(() =>
        {
            using FlagEvent flag = new(null) { Holder = EngineFixture.Engine };
            flag.SetTriggerPlayer(PlayerId.Player1, isTriggerPlayer: true);
            using FlagEvent flagCopy = flag.Copy<FlagEvent>(EngineFixture.Engine);
            SortedSet<PlayerId> flagPlayers = (SortedSet<PlayerId>)MemberNames.Field(typeof(FlagEvent), name: "_triggerPlayers")!.GetValue(flag)!;
            SortedSet<PlayerId> copiedPlayers = (SortedSet<PlayerId>)MemberNames.Field(typeof(FlagEvent), name: "_triggerPlayers")!.GetValue(flagCopy)!;
            Assert.NotSame(flagPlayers, copiedPlayers);
            flagCopy.SetTriggerPlayer(PlayerId.Player1, isTriggerPlayer: false);
            Assert.True(flag.GetTriggerPlayer(PlayerId.Player1));
            Assert.False(flagCopy.GetTriggerPlayer(PlayerId.Player1));

            using ArmyView view = new(null) { Holder = EngineFixture.Engine };
            _ = view.ConcealedForPlayers.Add(PlayerId.Player8);
            view.SetUnitConcealedForPlayer(index: 3, player: PlayerId.Player1, value: true);
            using ArmyView viewCopy = view.Copy<ArmyView>(EngineFixture.Engine);
            Assert.NotSame(view.ConcealedForPlayers, viewCopy.ConcealedForPlayers);
            Assert.NotSame(view.UnitConcealment[3], viewCopy.UnitConcealment[3]);
            _ = viewCopy.ConcealedForPlayers.Remove(PlayerId.Player8);
            viewCopy.SetUnitConcealedForPlayer(index: 3, player: PlayerId.Player1, value: false);
            Assert.Contains(PlayerId.Player8, collection: view.ConcealedForPlayers);
            Assert.DoesNotContain(PlayerId.Player8, collection: viewCopy.ConcealedForPlayers);
            Assert.True(view.GetUnitConcealedForPlayer(3, player: PlayerId.Player1));
            Assert.False(viewCopy.GetUnitConcealedForPlayer(3, player: PlayerId.Player1));
        });
    }

    private static void RoundTrip(string className, int[] seats, long stored, string member, int? slot = null)
    {
        using EngineObject source = Blank(className);
        Fill(source, member, slot, seats);
        EnginePersistableFactory factory = new(EngineFixture.Engine);
        SchemaClass schemaClass = s_schema.Get(className);
        ObjectNode tree = TreeWriter.Write(source, factory);
        ProjectedMembers.Omit(tree, schemaClass, schema: s_schema);
        Assert.Equal(stored, Stored(tree, member, slot));

        string engine = GameBoundary.PacketClassTable(schemaClass);
        byte[] image = OriginalBackend.Write(tree, schemaClass: schemaClass, schema: s_schema, engine: engine);
        byte[] rewritten = OriginalBackend.Write(OriginalBackend.Read(image, schemaClass: schemaClass, schema: s_schema, engine: engine), schemaClass: schemaClass, schema: s_schema, engine: engine);
        Assert.Equal(image, rewritten);

        JsonObject document = DocumentBackend.Write(tree, schemaClass, schema: s_schema, engine: "game");
        JsonObject again = DocumentBackend.Write(DocumentBackend.Read(document, schemaClass, schema: s_schema, engine: "game"), schemaClass, schema: s_schema, engine: "game");
        Assert.Equal(JsonWriter.ToUtf8(document), JsonWriter.ToUtf8(again));
        Assert.Equal(seats.Select(seat => $"Player[{seat}]"), Names(document, member, slot));

        using EngineObject loaded = Blank(className);
        TreeReader.Read(DocumentBackend.Read(document, schemaClass, schema: s_schema, engine: "game"), persistable: loaded, factory);
        Assert.Equal(seats, Players(loaded, member, slot));
        using EngineObject fromImage = Blank(className);
        TreeReader.Read(OriginalBackend.Read(image, schemaClass, schema: s_schema, engine: engine), persistable: fromImage, factory);
        Assert.Equal(seats, Players(fromImage, member, slot));
        Assert.Equal(image, Image(loaded));
        Assert.Equal(image, Image(fromImage));
    }

    private static void Fill(EngineObject source, string member, int? slot, int[] seats)
    {
        SortedSet<PlayerId> players = Set(source, member, slot);
        foreach (int seat in seats)
        {
            _ = players.Add(PlayerId.FromInt32(seat));
        }
    }

    private static long Stored(ObjectNode tree, string member, int? slot)
    {
        TreeValue? found = tree.Find(member);
        return slot is int index
            ? found is ListNode list ? ((IntegerNode)list.Items[index]).Value : 0
            : found is IntegerNode node ? node.Value : 0;
    }

    private static IEnumerable<string> Names(JsonObject document, string member, int? slot)
    {
        if (document[member] is not JsonArray list)
        {
            return [];
        }

        JsonValue value = slot is int index ? list.Items[index] : list;
        return value is JsonArray names ? names.Items.Select(item => ((JsonString)item).Value) : [];
    }

    private static IEnumerable<int> Players(EngineObject source, string member, int? slot)
        => Set(source, member, slot).Select(player => (int)player.Value);

    private static SortedSet<PlayerId> Set(EngineObject source, string member, int? slot) => source switch
    {
        FlagEvent => (SortedSet<PlayerId>)MemberNames.Field(typeof(FlagEvent), name: "_triggerPlayers")!.GetValue(source)!,
        ArmyView view when member == "ConcealedForPlayers" => view.ConcealedForPlayers,
        ArmyView view => view.UnitConcealment[slot!.Value],
        _ => throw new InvalidOperationException(source.GetType().Name),
    };

    private static byte[] Image(EngineObject engineObject)
    {
        ObjectNode root = TreeWriter.Write(engineObject, factory: new EnginePersistableFactory(EngineFixture.Engine));
        SchemaClass schemaClass = s_schema.Get(engineObject.EngineClass.StorageKey);
        ProjectedMembers.Omit(root, schemaClass, schema: s_schema);
        return OriginalBackend.Write(root, schemaClass: schemaClass, schema: s_schema, engine: GameBoundary.PacketClassTable(schemaClass));
    }

    private static EngineObject Blank(string className)
    {
        foreach (EngineClass engineClass in EngineClass.All)
        {
            if (engineClass.StorageKey == className)
            {
                return engineClass.CreateInstance(null, holder: EngineFixture.Engine);
            }
        }

        throw new InvalidOperationException($"The engine has no class {className}.");
    }

    private static void WithMap(Action body)
    {
        IDisposable previousScope = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);
        StrategicMap map = new(null, holder: EngineFixture.Engine)
        {
            Status = HexSpriteMapStatuses.Destroying
        };
        EngineFixture.SetMap(map);
        try
        {
            body();
        }
        finally
        {
            previousScope.Dispose();
            map.Dispose();
        }
    }
}

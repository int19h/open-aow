using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Mapping;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Commands;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

/// <summary>
/// A map of the original with a removed middle level (deviations.md section 356). The editor of the
/// original leaves the levels 0 and 2 then. No such file is at hand, and none of these maps is a file of
/// the original editor: each one is a real custom map, and the test takes the level out of its tree and
/// writes the result with the code of the port.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class LevelRenumberingTests
{
    private const string Map = "Athendore.hsm";

    private static readonly (int X, int Y, int Level) s_none = (-1, -1, -1);

    private static FormatSchema Schema => FormatSchema.Current;

    [Fact]
    public void AMapWithoutItsMiddleLevelOpens()
    {
        (ObjectNode root, string className) = ReadMap(TestData.RequireMap(Map));
        KeepLevels(root, kept: [0, 2]);
        (int X, int Y, int Level)[] stored = [.. Destinations(root)];
        Assert.Contains(stored, static place => place.Level == 2);
        Assert.Contains(stored, static place => place.Level == 1);
        byte[] file = File(root, className);

        WarningLogger logger = new();
        GameFileResult result;
        using (logger.Isolate())
        {
            result = GameBoundary.PrepareLoad(file, fileName: "gap.hsm", use: GameProfile.WorldMap, validators: []);
        }

        Assert.Null(result.Report.Error);
        Assert.StartsWith("equal", result.Report.OriginalRoundTrip, comparisonType: StringComparison.Ordinal);
        ObjectNode read = GameBoundary.ReadTree(result, use: GameProfile.WorldMap).Root;
        Assert.Equal([0, 1], Levels(read).Select(NumberOf));
        // A teleport to the level that is gone has the corner, as a new one has.
        Assert.Equal(stored.Select(static place => place.Level == 1 ? default : place with { Level = Math.Min(place.Level, 1) }), Destinations(read));
        Assert.Contains("gap.hsm: The levels of the map have the numbers 0, 2. They get new ones, from 0 up.", collection: logger.Texts);
        Assert.Equal(stored.Count(static place => place.Level == 1), logger.Texts.Count(static text => text.StartsWith("gap.hsm: Teleport.Destination is ", comparisonType: StringComparison.Ordinal)));
    }

    // The editor numbers a level that it adds with the count of the levels, so two levels can have one number.
    [Fact]
    public void ANumberThatTwoLevelsHaveIsNotGuessed()
    {
        (ObjectNode root, _) = ReadMap(TestData.RequireMap(Map));
        KeepLevels(root, kept: [0, 2, 2]);
        (int X, int Y, int Level)[] stored = [.. Destinations(root)];
        int armiesCount = ArmyLevels(root).Count();

        IReadOnlyList<string> findings = LevelRenumbering.Apply(root, schemaClass: Schema.Get("StrategicMap"), Schema);

        Assert.Equal([0, 1, 2], Levels(root).Select(NumberOf));
        Assert.Equal(stored.Select(static place => place.Level == 0 ? place : default), Destinations(root));
        Assert.Contains(findings, static finding => finding.Contains("no single level has the number 2", comparisonType: StringComparison.Ordinal));
        // An army keeps its own place, and that is on the level around it.
        Assert.Equal(armiesCount, ArmyLevels(root).Count());
        Assert.All(ArmyLevels(root), static pair => Assert.Equal(pair.Level, pair.Stored));
    }

    [Fact]
    public void AMapWithNumbersFromZeroUpStays()
    {
        (ObjectNode root, string className) = ReadMap(TestData.RequireMap(Map));
        byte[] before = GameBoundary.WriteImage(root, className, use: GameProfile.WorldMap);
        Assert.Empty(LevelRenumbering.Apply(root, schemaClass: Schema.Get(className), Schema));
        Assert.Equal(before, GameBoundary.WriteImage(root, className, use: GameProfile.WorldMap));
    }

    // A host sends its map as an image, and no file goes through the import.
    [Fact]
    public void AnImageInMemoryGetsTheNewNumbers()
    {
        (ObjectNode root, string className) = ReadMap(TestData.RequireMap(Map));
        KeepLevels(root, kept: [0, 2]);
        GameFileTree read = GameBoundary.ReadImageTree(GameBoundary.WriteImage(root, className, use: GameProfile.WorldMap), use: GameProfile.WorldMap);
        Assert.Equal([0, 1], Levels(read.Root).Select(NumberOf));
    }

    [Fact]
    public void TheMapInACampaignGetsTheNewNumbers()
    {
        (ObjectNode root, string className) = ReadMap(TestData.RequireMap(Map));
        KeepLevels(root, kept: [0, 2]);
        ObjectNode campaign = new(className: null, slot: null);
        campaign.Add("Map", GameBoundary.NestMap(root, className));
        byte[] file = GameBoundary.WriteImage(campaign, className: "WorldMapCampaign", use: GameProfile.Campaign);

        GameFileResult result = GameBoundary.PrepareLoad(file, fileName: "gap.acs", use: GameProfile.Campaign, validators: []);

        Assert.Null(result.Report.Error);
        NestedDocumentNode nested = Assert.IsType<NestedDocumentNode>(GameBoundary.ReadTree(result, use: GameProfile.Campaign).Root.Find("Map"));
        Assert.Equal([0, 1], Levels(nested.Root).Select(NumberOf));
    }

    /// <summary>The classes with a member that the schema calls a place of the map.</summary>
    public static TheoryData<string, string> PlaceMembers()
    {
        TheoryData<string, string> members = [];
        foreach (EngineClass engineClass in EngineClass.All.OrderBy(static item => item.StorageKey, comparer: StringComparer.Ordinal))
        {
            if (Schema.Find(engineClass.StorageKey) is not { } schemaClass)
            {
                continue;
            }

            foreach (SchemaProperty property in schemaClass.Properties.Where(static property => property.Place is not null || property.Codec is RunListCodec { HoldsPlaces: true }))
            {
                members.Add(schemaClass.Name, property.Name);
            }
        }

        return members;
    }

    // Both ways of giving new numbers reach every member that holds a place: the import over the tree, and
    // MapContainer.RemoveLevel over the objects.
    [Theory]
    [MemberData(nameof(PlaceMembers))]
    public void EachPlaceOfAMapFollowsItsLevel(string className, string member)
    {
        SchemaClass schemaClass = Schema.Get(className);
        SchemaProperty property = schemaClass.PropertyByName(member)!;
        // The view of a player is a position in the list and no number, so the import leaves it (TheViewsShowTheSameLevel).
        bool isPosition = property.ToString() == "Player.View";
        (int X, int Y, int Level) lost = className == "Teleport" ? default : s_none;

        Assert.Equal((3, 4, isPosition ? 2 : 1), InTree(2));
        Assert.Equal(isPosition ? (3, 4, 1) : lost, InTree(1));
        // A teleport needs a loaded map (ARemovedLevelOfALoadedMapMovesItsPlaces), and a player needs one for
        // its view (TheViewsShowTheSameLevel).
        if (className is not ("Teleport" or "Player"))
        {
            Assert.Equal((3, 4, 1), InGame(2));
            Assert.Equal(lost, InGame(1));
        }

        (int X, int Y, int Level) InTree(int level)
        {
            ObjectNode node = new(className, slot: 0);
            node.Add(member, Value(property, place: (3, 4, level)));
            // The map has three levels, so the position 2 stays one, and their numbers are 0, 2 and 5.
            ObjectNode map = new(className: null, slot: null);
            map.Add("Children", new ChildListNode([Container(0, 2, 5), node]));
            _ = LevelRenumbering.Apply(map, schemaClass: Schema.Get("StrategicMap"), Schema);
            return PlaceOf(node.Find(member));
        }

        (int X, int Y, int Level) InGame(int level)
        {
            EnginePersistableFactory factory = new(EngineFixture.Engine);
            EngineObject instance = EngineClass.All.First(item => item.StorageKey == className).CreateInstance(owner: null, holder: EngineFixture.Engine);
            ObjectNode node = new(className: null, slot: null);
            node.Add(member, Value(property, place: (3, 4, level)));
            if (schemaClass.PropertyByName("StructureClassId") is not null)
            {
                node.Add("StructureClassId", new IntegerNode(4, signed: true, value: EngineFixture.Engine.ClassTable.First().Key));
            }

            TreeReader.Read(node, persistable: instance, factory);
            instance.PersistFields(new Engine.Storage.TranslatePersister(new LevelMove(EngineFixture.Engine, numbers: new LevelNumbers([0, 2])), node: instance));
            return PlaceOf(TreeWriter.Write(instance, factory).Find(member));
        }
    }

    // A view is a position in the list of the levels: GetMapLevel(FViewL) at HSMAP.PAS:677. The level 2 is at the
    // position 2 before the removal of the level 1, and at 1 in the list without it. The removal in memory starts
    // from the first list, and a file has the second one. Both end at the position 1.
    [Theory]
    [InlineData(2, 1, 1, true)]
    [InlineData(0, 0, 0, true)]
    [InlineData(1, 2, 0, false)]
    public void TheViewsShowTheSameLevel(int before, int inFile, int expected, bool isKept)
    {
        (int X, int Y, int Level) expectedView = isKept ? (3, 4, expected) : s_none;
        SchemaProperty view = Schema.Get("Player").PropertyByName("View")!;
        ObjectNode player = new(className: "Player", slot: 0);
        player.Add("View", Value(view, place: (3, 4, inFile)));
        ObjectNode root = new(className: null, slot: null);
        root.Add("ViewMapLevel", new IntegerNode(4, signed: true, value: inFile));
        root.Add("Children", new ChildListNode([Container(0, 2), player]));
        IReadOnlyList<string> findings = LevelRenumbering.Apply(root, schemaClass: Schema.Get("StrategicMap"), Schema);
        Assert.Equal((expected, expectedView), ((int)((IntegerNode)root.Find("ViewMapLevel")!).Value, PlaceOf(player.Find("View"))));
        Assert.Equal(isKept ? 1 : 3, findings.Count);

        StrategicMap map = new(null, holder: EngineFixture.Engine);
        using IDisposable scope = EngineFixture.UseMap(map);
        MapContainer container = new(null) { Holder = EngineFixture.Engine, Map = map, Width = 4, Height = 4, LevelCount = 3 };
        map.MapContainer = container;
        for (int number = 0; number < 3; number++)
        {
            MapLevel level = new(container) { HexLevel = number };
            level.CreateMapFieldList(4, 4);
            IEngineAttachment.WalkAttachToEngine(level, engine: EngineFixture.Engine);
        }

        // Nobody is seated, so each player has the view from the end of his last turn.
        map.SeatedPlayer = null;
        map.Players[PlayerId.Player2].View = new MapCoordinate(3, 4, before);
        _ = map.SetViewPort(0, 0, before, 64, 64);
        map.RemoveMapLevel(1);
        MapCoordinate moved = map.Players[PlayerId.Player2].View;
        Assert.Equal((expected, expectedView), (map.ViewMapLevel, (moved.X, moved.Y, moved.MapLevel)));
    }

    // A save of a build with one more structure can have such an order. It keeps its number, as in the import.
    [Fact]
    public void AnOrderOfAnUnknownStructureKeepsItsParameter()
    {
        const int UnknownClassId = 999_999;
        ObjectNode order = new(className: null, slot: null);
        order.Add("StructureClassId", new IntegerNode(4, signed: true, value: UnknownClassId));
        order.Add("Param", new IntegerNode(4, signed: true, value: 2 << 16));
        StructureTokenEvent tokenEvent = new(null) { Holder = EngineFixture.Engine };
        TreeReader.Read(order, persistable: tokenEvent, factory: new EnginePersistableFactory(EngineFixture.Engine));
        tokenEvent.PersistFields(new Engine.Storage.TranslatePersister(new LevelMove(EngineFixture.Engine, numbers: new LevelNumbers([0, 2])), node: tokenEvent));
        Assert.Equal(2 << 16, tokenEvent.Param);
    }

    // The order of an altar has the target of its storm in a number.
    [Fact]
    public void TheStormOfAnAltarFollowsItsLevel()
    {
        SchemaProperty target = Schema.Get("StructureTokenEvent").PropertyByName("Param")!;
        ObjectNode order = new(className: "StructureTokenEvent", slot: 0);
        order.Add("Param", new IntegerNode(4, signed: true, value: 3 + (4 << 8) + (2 << 16)));
        order.Add("StructureClassId", new IntegerNode(4, signed: true, value: AltarOfDeath.ClassId));
        ObjectNode live = new(className: null, slot: null);
        foreach ((string name, TreeValue value) in order.Members)
        {
            live.Add(name, value);
        }

        ObjectNode map = new(className: null, slot: null);
        map.Add("Children", new ChildListNode([Container(0, 2), order]));
        _ = LevelRenumbering.Apply(map, schemaClass: Schema.Get("StrategicMap"), Schema);
        Assert.Equal((3, 4, 1), PlaceOf(order.Find(target.Name)));

        using IDisposable registered = BuildRoadTests.RegisterClasses([EngineClass.Of<AltarOfDeath>()]);
        StructureTokenEvent tokenEvent = new(null) { Holder = EngineFixture.Engine };
        TreeReader.Read(live, persistable: tokenEvent, factory: new EnginePersistableFactory(EngineFixture.Engine));
        tokenEvent.PersistFields(new Engine.Storage.TranslatePersister(new LevelMove(EngineFixture.Engine, numbers: new LevelNumbers([0, 2])), node: tokenEvent));
        Assert.Equal(3 + (4 << 8) + (1 << 16), tokenEvent.Param);
    }

    // MapContainer.RemoveLevel gives the same places as the import.
    [InstalledManifestFact]
    public void ARemovedLevelOfALoadedMapMovesItsPlaces()
    {
        using InvariantFlowTests.InstalledSession session = new();
        (int X, int Y, int Level)[] stored = [.. Destinations(ReadMap(TestData.RequireMap(Map)).Root)];
        StrategicMap map = Load(session, name: "whole.hsm", file: System.IO.File.ReadAllBytes(TestData.RequireMap(Map)));

        map.RemoveMapLevel(1);

        string own = Path.Combine(InstalledSave.Root, "Save", $"removed{FileBoundary.WriteExtension(DocumentKind.Map)}");
        FileBoundary.Save(own, profile: GameProfile.WorldMap, root: map, progress: null);
        using Stream stream = RtlHost.Files.Open(own, mode: FileOpenMode.Read);
        using MemoryStream bytes = new();
        stream.CopyTo(bytes);
        ObjectNode read = GameBoundary.ReadTree(GameBoundary.PrepareLoad(bytes.ToArray(), fileName: own, use: GameProfile.WorldMap, validators: []), use: GameProfile.WorldMap).Root;
        Assert.Equal([0, 1], Levels(read).Select(NumberOf));
        // The teleports on the level itself are gone with it.
        IEnumerable<(int X, int Y, int Level)> places = stored.Select(static place => place.Level == 1 ? default : place with { Level = Math.Min(place.Level, 1) });
        Assert.All(Destinations(read), place => Assert.Contains(place, collection: places));
        Assert.Contains(Destinations(read), static place => place.Level == 1);
    }

    // The played save has two levels. The lower one gets the number 2 with all its places, as in a game on a
    // map that lost its middle level.
    [InstalledManifestFact(playedSave: true)]
    public void AGameGoesOnWithoutItsMiddleLevel()
    {
        using InvariantFlowTests.InstalledSession session = new();
        (int, int, int) whole = Counts(session.Map);
        (ObjectNode root, string className) = ReadMap(InstalledSave.Save);
        ObjectNode container = ContainerOf(root);
        ObjectNode[] levels = [.. Levels(root)];
        Assert.Equal([0, 1], levels.Select(NumberOf));
        // The import moves the places from the level 1 to the level 2 when a level with another number stands between.
        ObjectNode between = ((ChildListNode)Container(0, 9).Find("Children")!).Children[1];
        container.Replace("Children", new ChildListNode([levels[0], between, AtSlot(levels[1], slot: 2)]));
        _ = LevelRenumbering.Apply(root, schemaClass: Schema.Get(className), Schema);
        container.Replace("Children", new ChildListNode([levels[0], AtSlot(Levels(root)[2], slot: 1)]));
        Assert.Equal([0, 2], Levels(root).Select(NumberOf));

        StrategicMap map = Load(session, name: "gap.asg", file: File(root, className));
        Assert.Equal(whole, Counts(map));
        Assert.Equal([0, 1], Enumerable.Range(0, count: map.MapContainer.LevelCount).Select(position => map.MapContainer[position].HexLevel));
        Assert.Equal([0, 1], Enumerable.Range(0, count: map.MapContainer.LevelCount).Select(position => map.MapContainer.GetField(5, 5, position).HexLevel));
        string own = Path.Combine(InstalledSave.Root, "Save", $"gap{FileBoundary.WriteExtension(DocumentKind.Save)}");
        FileBoundary.Save(own, profile: GameProfile.WorldMap, root: map, progress: null);
        map = Loaded(session, path: own);
        Assert.Equal(whole, Counts(map));
        int day = map.Day;
        for (int turn = 0; turn < 3 * map.Players.Count && map.Day < day + 2; turn++)
        {
            PlayerId current = map.CurrentPlayer ?? PlayerId.Player1;
            map.TokenManager.GetTokenControl(current).AddEvent(new EndTurnTokenEvent(null) { Holder = session.Engine, Player = current, Day = map.Day, Mode = EndTurnTokenEventMode.EndTurn });
            for (int step = 0; step < 500 && !map.TokenManager.PlayerReady(current); step++)
            {
                map.TokenManager.Process();
            }
        }

        Assert.Equal(day + 2, map.Day);
    }

    private static (int Units, int Structures, int Items) Counts(StrategicMap map) => (map.UnitControl.Count, map.StructureControl.Count, map.ItemControl.Count);

    private static StrategicMap Load(InvariantFlowTests.InstalledSession session, string name, byte[] file)
    {
        string path = Path.Combine(InstalledSave.Root, "Save", name);
        using (Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Create))
        {
            stream.Write(file);
        }

        return Loaded(session, path);
    }

    private static StrategicMap Loaded(InvariantFlowTests.InstalledSession session, string path)
    {
        _ = session.Engine.LoadHsm(path, edit: false, progress: null!, profile: GameProfile.WorldMap);
        StrategicMap map = (StrategicMap)session.Engine.HexSpriteMap!;
        map.Activate();
        return map;
    }

    internal static (ObjectNode Root, string ClassName) ReadMap(string path)
    {
        ImportSession session = new() { Schema = Schema, Limits = FormatLimits.Default, LegacyRules = [] };
        (ObjectNode root, SchemaClass schemaClass, _) = ((HsmProfile)GameProfile.WorldMap.Profile).ReadFile(System.IO.File.ReadAllBytes(path), session);
        return (root, schemaClass.Name);
    }

    internal static byte[] File(ObjectNode root, string className) => Cfs.Wrap(GameBoundary.WriteImage(root, className, use: GameProfile.WorldMap), level: HsmProfile.GameLevel);

    // Leaves these levels of a map with three, each with its old number. A level that comes twice is one that
    // the editor added at the end with the count of the levels as its number.
    private static void KeepLevels(ObjectNode root, int[] kept)
    {
        ObjectNode container = ContainerOf(root);
        ObjectNode[] levels = [.. Levels(root)];
        Assert.Equal([0, 1, 2], levels.Select(NumberOf));
        container.Replace("Children", new ChildListNode([.. kept.Select((number, slot) => AtSlot(levels[number], slot))]));
        container.Replace("LevelCount", new IntegerNode(1, signed: false, value: kept.Length));
        // The original counts its cities again when it saves the map.
        ((ObjectNode)root.Find("StructureControl")!).Replace("CityCount", new IntegerNode(4, signed: true, value: ObjectsOf(root, className: "City").Count()));
    }

    private static ObjectNode AtSlot(ObjectNode level, int slot)
    {
        ObjectNode copy = new(level.ClassName, slot);
        foreach ((string name, TreeValue value) in level.Members)
        {
            copy.Add(name, value);
        }

        return copy;
    }

    private static ObjectNode Container(params int[] numbers)
    {
        ObjectNode container = new(className: "MapContainer", slot: 6);
        container.Add("Children", new ChildListNode([.. numbers.Select((number, slot) =>
        {
            ObjectNode level = new(className: "MapLevel", slot);
            level.Add("HexLevel", new IntegerNode(1, signed: false, value: number));
            return level;
        })]));
        return container;
    }

    private static ObjectNode ContainerOf(ObjectNode root) => Assert.Single(((ChildListNode)root.Find("Children")!).Children, static child => child.ClassName == "MapContainer");

    private static IReadOnlyList<ObjectNode> Levels(ObjectNode root) => ((ChildListNode)ContainerOf(root).Find("Children")!).Children;

    private static int NumberOf(ObjectNode level) => level.Find("HexLevel") is IntegerNode number ? (int)number.Value : 0;

    private static IEnumerable<(int X, int Y, int Level)> Destinations(ObjectNode root)
        => ObjectsOf(root, className: "Teleport").Select(static teleport => PlaceOf(teleport.Find("Destination")));

    private static IEnumerable<(int Stored, int Level)> ArmyLevels(ObjectNode root)
        => Levels(root).SelectMany(static level => ObjectsOf(level, className: "Army").Select(army => (Stored: PlaceOf(army.Find("Location")).Level, Level: NumberOf(level))));

    internal static IEnumerable<ObjectNode> ObjectsOf(TreeValue value, string className)
    {
        IEnumerable<TreeValue> inside = value switch
        {
            ObjectNode node => node.Members.Select(static member => member.Value),
            ChildListNode children => children.Children,
            SequenceNode sequence => sequence.Items,
            SlotListNode slots => slots.Entries.Select(static entry => entry.Value),
            GridNode grid => grid.Fields,
            _ => [],
        };
        IEnumerable<ObjectNode> found = inside.SelectMany(item => ObjectsOf(item, className));
        return value is ObjectNode own && own.ClassName == className ? found.Prepend(own) : found;
    }

    private static TreeValue Value(SchemaProperty property, (int X, int Y, int Level) place)
    {
        long packed = place.X + (place.Y << 8) + (place.Level << 16);
        return property.Codec switch
        {
            CoordinateCodec coordinate => coordinate.Node(place),
            IntegerCodec integer => integer.Node(packed),
            RunListCodec list => new DefaultListNode(list.Width, defaultValue: -1, items: [packed]),
            _ => throw new NotSupportedException(property.ToString()),
        };
    }

    // The place of a stored member. An empty path has no place.
    private static (int X, int Y, int Level) PlaceOf(TreeValue? value)
    {
        long? packed = value switch
        {
            IntegerNode number => number.Value,
            DefaultListNode { Items: [long step] } => step,
            DefaultListNode => PackedPlace.None,
            _ => null,
        };
        return packed is { } number32 ? ((sbyte)number32, (sbyte)(number32 >> 8), (sbyte)(number32 >> 16)) : CoordinateCodec.Parts(value as RecordNode);
    }
}

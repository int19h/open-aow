using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class UnitSelectionPersistenceTests
{
    private static readonly FormatSchema s_schema = FormatSchema.Current;

    [Fact]
    public void JoinAllIsTheDefaultAndAFullSnapshotKeepsItsBits()
    {
        using UnitMapScope scope = new();
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine);
        log.UnitIds.AddRange([21, 22, 23]);
        log.SelectAll();
        Assert.Null(Document(log)["SelectedUnits"]);
        Assert.True(Load(log, image: Image(log)).SelectionIsAll);

        log.SelectUnits([22, 23]);
        JsonObject document = Document(log);
        string[] selectedNames = Names(document);
        Assert.Equal(2, selectedNames.Length);
        Assert.Equal("Unit[22]", selectedNames[0]);
        Assert.Equal("Unit[23]", selectedNames[1]);
        Assert.Equal(0b0110, SelectionMasks.WriteIds(Load(log, image: Image(log)).SelectedUnits, log.UnitIds, isAll: false));

        log.SelectUnits([]);
        Assert.Empty(Names(Document(log)));
        Assert.Empty(Load(log, image: Image(log)).SelectedUnits);
    }

    [Fact]
    public void JoinIdsAreTheOnlyStoredSelection()
    {
        using UnitMapScope scope = new();
        Unit first = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 21, Player = PlayerId.Independent });
        Unit third = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 23, Player = PlayerId.Independent });
        Unit fourth = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 24, Player = PlayerId.Independent });
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine);
        log.SelectUnits([22, 23]);
        log.UnitIds.AddRange([21, 22, 23, 24]);
        using UnitUserList listed = new(null) { Holder = EngineFixture.Engine };

        TroopSelection selected = log.SelectJoinUnits(listed);
        Assert.Equal([third], selected.ToArray());
        Assert.Equal([first, third, fourth], [.. listed.Units], comparer: ReferenceEqualityComparer.Instance);
        Assert.Equal([22, 23], [.. log.SelectedUnits]);
    }

    [Fact]
    public void AGoneSelectedUnitKeepsItsIdInTheNextSaveAndExport()
    {
        using UnitMapScope scope = new();
        Unit first = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 21, Player = PlayerId.Independent });
        Unit gone = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 22, Player = PlayerId.Independent });
        Unit third = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 23, Player = PlayerId.Independent });
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine);
        log.UnitIds.AddRange([21, 22, 23]);
        log.SelectUnits([22, 23]);
        gone.UnitStatus |= UnitStatuses.Killed;

        using HeroJoinEventLog loaded = new(null, holder: EngineFixture.Engine);
        _ = Load(loaded, image: Image(log));
        Assert.Equal([22, 23], loaded.SelectedUnits);
        Assert.Equal(["Unit[22]", "Unit[23]"], Names(Document(loaded)));
        Assert.Equal(Image(log), ExportedImage(loaded));

        using UnitUserList listed = new(null) { Holder = EngineFixture.Engine };
        TroopSelection selected = loaded.SelectJoinUnits(listed);
        Assert.Equal([first, third], [.. listed.Units], comparer: ReferenceEqualityComparer.Instance);
        Assert.Equal([third], selected.ToArray());
    }

    [Fact]
    public void ArmyInfoAllIsTheDefaultAndAFullSnapshotKeepsItsBits()
    {
        using UnitMapScope scope = new();
        using UnitResourceScope resources = new();
        UnitResource resource = resources.Resource;
        Unit first = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resource });
        Unit second = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 32, UnitResource = resource });
        using ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        Assert.True(log.ArmyView.AddUnit(first));
        Assert.True(log.ArmyView.AddUnit(second));
        log.SelectAll();
        Assert.Null(Document(log)["SelectedUnits"]);
        Assert.True(Load(log, image: ExportedImage(log)).SelectedUnits.IsLiveAll);
        Assert.Equal(2, log.ArmyView.Units.Count);

        Unit fullFirst = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resource });
        Unit fullSecond = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 32, UnitResource = resource });
        using Army source = new(null) { Holder = EngineFixture.Engine };
        Assert.True(source.AddUnit(fullFirst));
        Assert.True(source.AddUnit(fullSecond));
        using ArmyInfoEventLog full = new(null, holder: EngineFixture.Engine);
        full.ArmyView.Setup(source, units: TroopSelection.All(source));
        full.SelectCopies(TroopSelection.Of(full.ArmyView.Units));
        JsonObject document = Document(full);
        string[] selectedNames = Names(document);
        Assert.Equal(2, selectedNames.Length);
        Assert.Equal($"Unit[{fullFirst.UnitId}]", selectedNames[0]);
        Assert.Equal($"Unit[{fullSecond.UnitId}]", selectedNames[1]);
        using ArmyInfoEventLog loaded = new(null, holder: EngineFixture.Engine);
        _ = Load(loaded, image: Image(full));
        Assert.Equal(2, loaded.ArmyView.Units.Count);
        Assert.Equal(2, loaded.SelectedUnits.Count);
        Assert.Equal(0b11, SelectionMasks.Write(loaded.SelectedUnits, units: loaded.ArmyView.Units));

        full.SelectCopies(default);
        Assert.Empty(Names(Document(full)));
        Assert.Empty(Load(full, image: Image(full)).SelectedUnits);
    }

    [Fact]
    public void SelectionBeforeViewSetupSelectsTheSameCopy()
    {
        using UnitMapScope scope = new();
        using UnitResourceScope resources = new();
        using Army source = new(null) { Holder = EngineFixture.Engine };
        Unit unit = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resources.Resource });
        Assert.True(source.AddUnit(unit));
        using ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        log.ArmyView.Setup(source, units: TroopSelection.All(source));
        log.SelectCopies(TroopSelection.Of(source.Units, selected: [unit]));
        Assert.Equal(0b01, SelectionMasks.Write(log.SelectedUnits, units: log.ArmyView.Units));
        Assert.Equal([log.ArmyView.Units[0]], log.SelectedUnits.ToArray());
    }

    [Fact]
    public void SelectCopiesRefusesAUnitWhosePositionHasNoCopy()
    {
        using UnitMapScope scope = new();
        using UnitResourceScope resources = new();
        using Army source = new(null) { Holder = EngineFixture.Engine };
        Unit first = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resources.Resource });
        Unit second = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 32, UnitResource = resources.Resource });
        Assert.True(source.AddUnit(first));
        Assert.True(source.AddUnit(second));
        using ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        log.ArmyView.Setup(source, units: TroopSelection.Of(source.Units, selected: [second]));

        _ = Assert.Throws<ArgumentException>(() => log.SelectCopies(TroopSelection.Of(source.Units, selected: [second])));
        Assert.Empty(log.SelectedUnits);
    }

    [Fact]
    public void EmptyLogsKeepLiveAllAndAnEmptySnapshot()
    {
        using HeroJoinEventLog join = new(null, holder: EngineFixture.Engine);
        join.SelectUnits([]);
        Assert.Empty(Names(Document(join)));
        Assert.Empty(Load(join, image: Image(join)).SelectedUnits);
        join.SelectAll();
        Assert.Null(Document(join)["SelectedUnits"]);
        Assert.True(Load(join, image: ExportedImage(join)).SelectionIsAll);

        using ArmyInfoEventLog info = new(null, holder: EngineFixture.Engine);
        info.SelectCopies(default);
        Assert.Empty(Names(Document(info)));
        Assert.Empty(Load(info, image: Image(info)).SelectedUnits);
        info.SelectAll();
        Assert.Null(Document(info)["SelectedUnits"]);
        Assert.True(Load(info, image: ExportedImage(info)).SelectedUnits.IsLiveAll);
    }

    [Fact]
    public void ADuplicatedJoinIdLoadsTheWholeOffer()
    {
        using UnitMapScope scope = new();
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine);
        log.UnitIds.AddRange([21, 21, 22]);
        log.SelectUnits([21]);
        byte[] first = Image(log);
        log.SelectUnits([22]);
        byte[] third = Image(log);
        int offset = Assert.Single(Enumerable.Range(0, count: first.Length), predicate: i => first[i] != third[i]);
        first[offset] = 0b0010;

        using HeroJoinEventLog loaded = new(null, holder: EngineFixture.Engine);
        _ = Load(loaded, image: first);
        Assert.Equal([21, 21, 22], loaded.UnitIds);
        Assert.Equal([21], loaded.SelectedUnits);
    }

    [Fact]
    public void DuplicatedArmyInfoIdsLoadBothCopies()
    {
        using UnitMapScope scope = new();
        using UnitResourceScope resources = new();
        Unit first = new(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resources.Resource };
        Unit second = new(null) { Holder = EngineFixture.Engine, UnitId = 32, UnitResource = resources.Resource };
        using ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        Assert.True(log.ArmyView.AddUnit(first));
        Assert.True(log.ArmyView.AddUnit(second));
        log.SelectCopies(TroopSelection.Of(log.ArmyView.Units, selected: [log.ArmyView.Units[0]]));
        byte[] firstImage = Image(log);
        log.SelectCopies(TroopSelection.Of(log.ArmyView.Units, selected: [log.ArmyView.Units[1]]));
        byte[] secondImage = Image(log);
        int offset = Assert.Single(Enumerable.Range(0, count: firstImage.Length), predicate: i => firstImage[i] != secondImage[i]);
        second.UnitId = 31;
        byte[] duplicate = Image(log);
        duplicate[offset] = 0b0010;

        using ArmyInfoEventLog loaded = new(null, holder: EngineFixture.Engine);
        _ = Load(loaded, image: duplicate);
        Assert.Equal(2, loaded.ArmyView.Units.Count);
        _ = Assert.Single(loaded.SelectedUnits);
        Assert.Same(loaded.ArmyView.Units[0], loaded.SelectedUnits[0]);
    }

    [Fact]
    public void AnOriginalMaskOutsideTheOfferReportsTheSelectionLocation()
    {
        using UnitMapScope scope = new();
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine);
        log.UnitIds.AddRange([21, 22]);
        log.SelectUnits([21]);
        byte[] first = Image(log);
        log.SelectUnits([22]);
        byte[] second = Image(log);
        int offset = Assert.Single(Enumerable.Range(0, count: first.Length), predicate: i => first[i] != second[i]);
        first[offset] = 0b0100;

        using HeroJoinEventLog damaged = new(null, holder: EngineFixture.Engine);
        ConversionException error = Assert.Throws<ConversionException>(() => Load(damaged, image: first));
        Assert.Equal(Codes.Range, error.Diagnostic.Code);
        Assert.Equal("root.SelectedUnits", error.Diagnostic.Path);
        Assert.Equal(offset, error.Diagnostic.Offset);
        Assert.Contains("root.SelectedUnits", error.Diagnostic.ToString(), comparisonType: StringComparison.Ordinal);
    }

    private sealed class UnitResourceScope : IDisposable
    {
        private readonly UnitResourceList _previous = EngineFixture.Engine.GamePack.UnitResources;
        private readonly UnitResourceList _resources = new(null) { Holder = EngineFixture.Engine };

        internal UnitResourceScope()
        {
            Resource = new UnitResource(null) { Holder = EngineFixture.Engine };
            Resource.SetArrayOwner(_resources, index: 0);
            EngineFixture.Engine.GamePack.UnitResources = _resources;
        }

        internal UnitResource Resource { get; }

        public void Dispose()
        {
            EngineFixture.Engine.GamePack.UnitResources = _previous;
            _resources.Clear();
            _resources.Dispose();
        }
    }

    private static JsonObject Document(EngineObject log)
    {
        SchemaClass schemaClass = s_schema.Get(log.EngineClass.StorageKey);
        return DocumentBackend.Write(TreeWriter.Write(log, factory: new EnginePersistableFactory(EngineFixture.Engine)), schemaClass: schemaClass, schema: s_schema, engine: "game");
    }

    private static string[] Names(JsonObject document) => document["SelectedUnits"] is JsonArray selected
        ? [.. selected.Items.Select(item => ((JsonString)item).Value)]
        : throw new InvalidOperationException("The selection is not a list.");

    private static byte[] ExportedImage(EngineObject log)
    {
        SchemaClass schemaClass = s_schema.Get(log.EngineClass.StorageKey);
        ObjectNode tree = DocumentBackend.Read(Document(log), schemaClass: schemaClass, schema: s_schema, engine: "game");
        return OriginalBackend.Write(tree, schemaClass: schemaClass, schema: s_schema, engine: "game");
    }

    private static byte[] Image(EngineObject log)
    {
        SchemaClass schemaClass = s_schema.Get(log.EngineClass.StorageKey);
        return OriginalBackend.Write(TreeWriter.Write(log, factory: new EnginePersistableFactory(EngineFixture.Engine)), schemaClass: schemaClass, schema: s_schema, engine: "game");
    }

    private static T Load<T>(T log, byte[] image) where T : EngineObject
    {
        SchemaClass schemaClass = s_schema.Get(log.EngineClass.StorageKey);
        TreeReader.Read(OriginalBackend.Read(image, schemaClass: schemaClass, schema: s_schema, engine: "game"), persistable: log, factory: new EnginePersistableFactory(EngineFixture.Engine));
        return log;
    }
}

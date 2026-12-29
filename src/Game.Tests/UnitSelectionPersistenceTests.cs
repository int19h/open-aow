using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Formats.Tree;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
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
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine) { Selection = 255 };
        log.UnitIds.AddRange([21, 22, 23]);
        Assert.Null(Document(log)["SelectedUnits"]);
        Assert.Equal(255, Load(log, image: Image(log)).Selection);

        log.Selection = 0b0110;
        JsonObject document = Document(log);
        string[] selectedNames = Names(document);
        Assert.Equal(2, selectedNames.Length);
        Assert.Equal("Unit[22]", selectedNames[0]);
        Assert.Equal("Unit[23]", selectedNames[1]);
        Assert.Equal(0b0110, Load(log, image: Image(log)).Selection);

        log.Selection = 0;
        Assert.Empty(Names(Document(log)));
        Assert.Equal(0, Load(log, image: Image(log)).Selection);
    }

    [Fact]
    public void JoinIdsAreTheOnlyStoredSelection()
    {
        using UnitMapScope scope = new();
        Unit first = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 21, Player = PlayerId.Independent });
        Unit third = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 23, Player = PlayerId.Independent });
        Unit fourth = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 24, Player = PlayerId.Independent });
        using HeroJoinEventLog log = new(null, holder: EngineFixture.Engine) { Selection = 0b0110 };
        log.UnitIds.AddRange([21, 22, 23, 24]);
        using UnitUserList listed = new(null) { Holder = EngineFixture.Engine };

        TroopSelection selected = log.SelectJoinUnits(listed);
        Assert.Equal([third], selected.ToArray());
        Assert.Equal([first, third, fourth], [.. listed.Units], comparer: ReferenceEqualityComparer.Instance);
        Assert.Equal([22, 23], [.. log.SelectedUnits]);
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
        Assert.Equal(255, Load(log, image: ExportedImage(log)).Selection);
        Assert.Equal(2, log.ArmyView.Units.Count);

        Unit fullFirst = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resource });
        Unit fullSecond = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 32, UnitResource = resource });
        using Army source = new(null) { Holder = EngineFixture.Engine };
        Assert.True(source.AddUnit(fullFirst));
        Assert.True(source.AddUnit(fullSecond));
        using ArmyInfoEventLog full = new(null, holder: EngineFixture.Engine);
        full.ArmyView.Setup(source, selection: 255);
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
        Assert.Equal(0b11, loaded.Selection);

        full.Selection = 0;
        Assert.Empty(Names(Document(full)));
        Assert.Equal(0, Load(full, image: Image(full)).Selection);
    }

    [Fact]
    public void SelectionBeforeViewSetupSelectsTheSameCopy()
    {
        using UnitMapScope scope = new();
        using UnitResourceScope resources = new();
        using Army source = new(null) { Holder = EngineFixture.Engine };
        Unit unit = scope.Register(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 31, UnitResource = resources.Resource });
        Assert.True(source.AddUnit(unit));
        using ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine) { Selection = 1 };
        log.ArmyView.Setup(source, selection: 255);
        Assert.Equal(1, log.Selection);
        Assert.Equal([log.ArmyView.Units[0]], log.SelectedUnits.ToArray());
    }

    [Fact]
    public void EmptyLogsKeepLiveAllAndAnEmptySnapshot()
    {
        using HeroJoinEventLog join = new(null, holder: EngineFixture.Engine) { Selection = 0 };
        Assert.Empty(Names(Document(join)));
        Assert.Equal(0, Load(join, image: Image(join)).Selection);
        join.Selection = 255;
        Assert.Null(Document(join)["SelectedUnits"]);
        Assert.Equal(255, Load(join, image: ExportedImage(join)).Selection);

        using ArmyInfoEventLog info = new(null, holder: EngineFixture.Engine) { Selection = 0 };
        Assert.Empty(Names(Document(info)));
        Assert.Equal(0, Load(info, image: Image(info)).Selection);
        info.SelectAll();
        Assert.Null(Document(info)["SelectedUnits"]);
        Assert.Equal(255, Load(info, image: ExportedImage(info)).Selection);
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
        SchemaClass classValue = s_schema.Get(log.EngineClass.StorageKey);
        return DocumentBackend.Write(TreeWriter.Write(log, factory: new EnginePersistableFactory(EngineFixture.Engine)), classValue: classValue, schema: s_schema, engine: "game");
    }

    private static string[] Names(JsonObject document) => document["SelectedUnits"] is JsonArray selected
        ? [.. selected.Items.Select(item => ((JsonString)item).Value)]
        : throw new InvalidOperationException("The selection is not a list.");

    private static byte[] ExportedImage(EngineObject log)
    {
        SchemaClass classValue = s_schema.Get(log.EngineClass.StorageKey);
        ObjectNode tree = DocumentBackend.Read(Document(log), classValue: classValue, schema: s_schema, engine: "game");
        return OriginalBackend.Write(tree, classValue: classValue, schema: s_schema, engine: "game");
    }

    private static byte[] Image(EngineObject log)
    {
        SchemaClass classValue = s_schema.Get(log.EngineClass.StorageKey);
        return OriginalBackend.Write(TreeWriter.Write(log, factory: new EnginePersistableFactory(EngineFixture.Engine)), classValue: classValue, schema: s_schema, engine: "game");
    }

    private static T Load<T>(T log, byte[] image) where T : EngineObject
    {
        SchemaClass classValue = s_schema.Get(log.EngineClass.StorageKey);
        TreeReader.Read(OriginalBackend.Read(image, classValue: classValue, schema: s_schema, engine: "game"), objectValue: log, factory: new EnginePersistableFactory(EngineFixture.Engine));
        return log;
    }
}

using System.Reflection;
using Aow.Engine;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Tree;
using Aow.Game.Combat;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// A read that fails after the new map is current puts the installed map back and disposes
/// only the new one. Issue 725 covers a file, a campaign map and a setup stream.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class TemporaryMapInstallTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"open-aow-install-{Guid.NewGuid():N}");
    private readonly IFileSystem _previous = RtlHost.Files;

    public TemporaryMapInstallTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_root, "root", "Install"));
        _ = Directory.CreateDirectory(Path.Combine(_root, "user"));
    }

    public void Dispose()
    {
        EngineFixture.Engine.FailMapActivation = null;
        RtlHost.Files = _previous;
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void AFileReadThatFailsInTheMiddleRestoresTheInstalledMap()
    {
        UseLayers();
        string source = WriteTactical("beside.ohsm");
        EngineClass[] combat = RegisterCombat();
        try
        {
            WithParkedMap(body: (engine, parked) =>
            {
                CapturedMap failed = new();
                failed.Arm(engine);
                (GameMap? Map, FileLogRecord? Record) read = engine.ReadGameBeside(source, progress: null, profile: GameProfile.TacticalMap);
                AssertRestored(engine, parked: parked, failed: failed.Map, read: read.Map, recorded: read.Record);
            });
        }
        finally
        {
            EngineFixture.Engine.UnregisterEngineClasses(combat);
        }
    }

    [Fact]
    public void ACampaignReadThatFailsInTheMiddleRestoresTheInstalledMap()
    {
        GameEngine engine = EngineFixture.Engine;
        WorldMapCampaign? previousCampaign = engine.Campaign;
        WorldMapCampaign campaign = new(null) { Holder = engine, Map = NestedMaps.FromDocument(MapDocument()) };
        SetCampaign(engine, campaign: campaign);
        try
        {
            WithParkedMap(body: (parkedEngine, parked) =>
            {
                CapturedMap failed = new();
                failed.Arm(parkedEngine);
                (GameMap? Map, FileLogRecord? Record) opened = parkedEngine.LoadCampaignMap(null);
                // The campaign load returns no map. A failed read leaves the parked map in place.
                AssertRestored(parkedEngine, parked: parked, failed: failed.Map, read: opened.Map, recorded: opened.Record);
                Assert.Same(campaign, parkedEngine.Campaign);
                Assert.NotNull(campaign.Map);
            });
        }
        finally
        {
            engine.FailMapActivation = null;
            SetCampaign(engine, campaign: previousCampaign);
            campaign.Dispose();
        }
    }

    [Fact]
    public void ASetupStreamThatFailsInTheMiddleRestoresTheInstalledMap()
    {
        WithParkedMap(body: (engine, parked) =>
        {
            CapturedMap failed = new();
            failed.Arm(engine);
            byte[] bytes = GameFiles.Write(MapDocument());
            using MemoryStream stream = new(bytes);
            List<DroppedObject> dropped = [];
            (GameMap? Map, FileLogRecord? Record) read = engine.ReadDetachedMap(stream, dropped: dropped, fileName: "setup.oasg");
            AssertRestored(engine, parked: parked, failed: failed.Map, read: read.Map, recorded: read.Record);
        });
    }

    private sealed class CapturedMap
    {
        public GameMap? Map { get; private set; }

        public void Arm(GameEngine engine)
            => engine.FailMapActivation = map =>
            {
                Map = map;
                throw new IOException("activation failed");
            };
    }

    private static void AssertRestored(GameEngine engine, CombatMap parked, GameMap? failed, GameMap? read, FileLogRecord? recorded)
    {
        Assert.Null(read);
        Assert.Same(parked, engine.HexSpriteMap);
        Assert.NotNull(failed);
        Assert.True(failed.Status.Contains(HexSpriteMapStatuses.Destroying));
        Assert.False(parked.Status.Contains(HexSpriteMapStatuses.Destroying));
        Assert.Equal(HexSpriteEngineStatuses.None, engine.Status & HexSpriteEngineStatuses.LoadingHsm);
        string text = recorded?.ToString() ?? "";
        Assert.Contains("activation failed", text);
    }

    private static void WithParkedMap(Action<GameEngine, CombatMap> body)
    {
        GameEngine engine = EngineFixture.Engine;
        GameMap? previous = engine.HexSpriteMap;
        CombatMap parked = new(owner: null, holder: engine);
        engine.SetHexSpriteMapWithoutCurrentMap(parked);
        try
        {
            body(engine, parked);
        }
        finally
        {
            engine.FailMapActivation = null;
            engine.SetHexSpriteMapWithoutCurrentMap(previous);
            parked.Dispose();
        }
    }

    private void UseLayers() => RtlHost.Files = new LayeredFileSystem(Path.Combine(_root, "root"), userDirectory: Path.Combine(_root, "user"));

    private string WriteTactical(string leaf)
    {
        string source = Path.Combine(_root, "root", "Install", leaf);
        using Stream stream = RtlHost.Files.Open(source, mode: FileOpenMode.Create);
        byte[] bytes = GameFiles.Write(TacticalDocument());
        stream.Write(bytes);
        return source;
    }

    private static EngineClass[] RegisterCombat()
    {
        EngineClass[] combat = [.. new[] { EngineClass.Of<CombatMap>(), EngineClass.Of<CombatMapLevel>() }.Where(engineClass => !EngineFixture.Engine.ClassTable.ContainsKey(engineClass.ClassId))];
        EngineFixture.Engine.RegisterEngineClasses(combat);
        return combat;
    }

    private static void SetCampaign(GameEngine engine, WorldMapCampaign? campaign)
    {
        PropertyInfo property = typeof(GameEngine).GetProperty(nameof(GameEngine.Campaign))
            ?? throw new InvalidOperationException(nameof(GameEngine.Campaign));
        property.SetValue(obj: engine, value: campaign);
    }

    private static JsonObject TacticalDocument()
    {
        JsonObject level = new JsonObject()
            .Add("$class", new JsonString("CombatMapLevel"))
            .Add("Explored", LevelPictures.Explored(3, 2, static (x, y) => (x * 10) + y + 1));
        JsonObject container = new JsonObject()
            .Add("$class", new JsonString("MapContainer"))
            .Add("Width", new JsonInteger(3)).Add("Height", new JsonInteger(2))
            .Add("Levels", new JsonObject().Add("Surface", level));
        JsonObject root = new JsonObject()
            .Add("$class", new JsonString("CombatMap")).Add("ViewPixelX", new JsonInteger(12)).Add("ViewPixelY", new JsonInteger(8))
            .Add("Map", container);
        return new JsonObject()
            .Add("$format", new JsonString(OwnFormat.FormatName)).Add("$version", new JsonInteger(OwnFormat.CurrentVersion)).Add("$kind", new JsonString("map"))
            .Add("$container", new JsonObject().Add("profile", new JsonString("tactical-hsm")).Add("compression", new JsonString("cfs")).Add("level", new JsonInteger(2)))
            .Add("root", root);
    }

    private static JsonObject MapDocument()
    {
        JsonObject level = new JsonObject()
            .Add("$class", new JsonString("MapLevel"));
        JsonObject container = new JsonObject()
            .Add("$class", new JsonString("MapContainer"))
            .Add("Width", new JsonInteger(1))
            .Add("Height", new JsonInteger(1))
            .Add("Levels", new JsonObject().Add("Surface", level));
        JsonObject players = new JsonObject()
            .Add("Player[0]", new JsonObject().Add("Race", new JsonString("Human")).Add("LeaderSetup", new JsonObject().Add("Kind", new JsonString("Human.Leader"))))
            .Add("Player[1]", new JsonObject().Add("Race", new JsonString("Human")).Add("LeaderSetup", new JsonObject().Add("Kind", new JsonString("Human.Leader"))));
        JsonObject root = new JsonObject()
            .Add("$class", new JsonString("StrategicMap"))
            .Add("Day", new JsonInteger(4))
            .Add("Players", players)
            .Add("Map", container);
        return new JsonObject()
            .Add("$format", new JsonString(OwnFormat.FormatName))
            .Add("$version", new JsonInteger(OwnFormat.CurrentVersion))
            .Add("$kind", new JsonString("save"))
            .Add("$container", new JsonObject().Add("profile", new JsonString("world-hsm")).Add("compression", new JsonString("cfs")).Add("level", new JsonInteger(2)))
            .Add("root", root);
    }
}

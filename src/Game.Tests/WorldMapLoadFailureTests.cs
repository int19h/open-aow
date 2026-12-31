using System.Reflection;
using Aow.Engine;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class WorldMapLoadFailureTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"open-aow-world-map-{Guid.NewGuid():N}");
    private bool _registeredCampaign;
    private SoundSystem? _sound;
    private SongPlayer? _songs;

    public WorldMapLoadFailureTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_directory, "root", "Scenario", "Campaign"));
        _ = Directory.CreateDirectory(Path.Combine(_directory, "user"));
    }

    public void Dispose()
    {
        AudioHost.SoundSystem = _sound;
        AudioHost.SongPlayer = _songs;
        if (_registeredCampaign)
        {
            EngineFixture.Engine.UnregisterEngineClasses([EngineClass.Of<WorldMapCampaign>()]);
        }

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(WorldMapCampaignState.NewSpheres)]
    [InlineData(WorldMapCampaignState.LoadScenario)]
    public void AFailedScenarioLoadRestoresTheWorldControls(WorldMapCampaignState state)
    {
        (WorldMap world, WorldMapCampaign campaign, Component owner, _) = Prepare(state);
        using (owner)
        {
            world.UpdateCampaignState();

            Assert.Equal(WorldMapCampaignState.ChoosePath, campaign.State);
            Assert.Equal(0, campaign.CurrentScenarioId);
            Assert.Null(campaign.NextScenarioId);
            Assert.True(world.SetButton.Visible);
            Assert.True(world.ShowButton.Visible);
            Assert.True(world.QuitButton.Visible);
            Assert.True(world.Path1Image.Visible);
        }
    }

    [Fact]
    public void AClosedCampaignFolderShowsItsMessage()
    {
        (WorldMap world, _, Component owner, _) = Prepare(state: WorldMapCampaignState.LoadScenario);
        using (owner)
        {
            Directory.Delete(Path.Combine(_directory, "root", "Scenario", "Campaign"));
            string? shown = null;
            LegacyApplication.MessageHandler = text => shown = text;

            world.UpdateCampaignState();

            Assert.NotNull(shown);
            Assert.Contains("The campaign folder did not open.", shown, comparisonType: StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AFailedTransferLeavesTheWorldControlsAndTheSelection()
    {
        (WorldMap world, WorldMapCampaign campaign, Component owner, UIContext ui) = Prepare(state: WorldMapCampaignState.Transfer);
        using (owner)
        {
            _ = ui.Add(new CampaignTransferDialog(ui));
            campaign.TransferSettings.SelectedHeroes.Add(7);
            world.SetButton.Visible = false;
            world.ShowButton.Visible = false;
            world.QuitButton.Visible = false;

            world.UpdateCampaignState();

            Assert.Equal(WorldMapCampaignState.ChoosePath, campaign.State);
            Assert.Null(campaign.NextScenarioId);
            Assert.True(world.SetButton.Visible);
            Assert.True(world.ShowButton.Visible);
            Assert.True(world.QuitButton.Visible);
            Assert.Contains(7, collection: campaign.TransferSettings.SelectedHeroes);
        }
    }

    [Theory]
    [InlineData(WorldMapCampaignState.NewSpheres)]
    [InlineData(WorldMapCampaignState.LoadScenario)]
    public void FailedLoadsKeepTheCampaignMap(WorldMapCampaignState state)
    {
        (WorldMap world, WorldMapCampaign campaign, Component owner, _) = Prepare(state);
        using (owner)
        {
            RecordingSoundSystem sound = (RecordingSoundSystem)AudioHost.SoundSystem!;
            NestedDocumentNode held = NestedMaps.FromDocument(MapDocument());
            campaign.Map = held;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                campaign.SelectNextScenario(1);
                campaign.State = state;
                world.UpdateCampaignState();
                Assert.Same(held, campaign.Map);
                Assert.Equal(0, campaign.CurrentScenarioId);
                Assert.Null(campaign.NextScenarioId);
            }

            Assert.Empty(sound.SongRequests);
            string saved = Path.Combine(_directory, "user", "after-failure.oacg");
            FileBoundary.Save(saved, profile: GameProfile.Campaign, root: campaign, progress: null);
            GameFileTree tree = FileBoundary.OpenOrRaise(saved, profile: GameProfile.Campaign);
            (WorldMapCampaign? Campaign, FileLogRecord? Record) read = EngineFixture.Engine.TryReadCampaign(saved, tree, dropped: null);
            WorldMapCampaign? loaded = read.Campaign;
            Assert.NotNull(loaded);
            try
            {
                Assert.NotNull(loaded.Map);
                JsonObject document = GameBoundary.PrepareSave(loaded.Map.Root, className: loaded.Map.ClassName, fileName: null, use: GameProfile.WorldMap, validators: []).Document!;
                JsonObject root = (JsonObject)document["root"]!;
                JsonObject mapContainer = (JsonObject)root["Map"]!;
                _ = Assert.Single(((JsonObject)mapContainer["Levels"]!).Members);
            }
            finally
            {
                loaded.Dispose();
            }
        }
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

    private (WorldMap, WorldMapCampaign Campaign, Component Owner, UIContext UI) Prepare(WorldMapCampaignState state)
    {
        _sound = AudioHost.SoundSystem;
        _songs = AudioHost.SongPlayer;
        AudioHost.SoundSystem = new RecordingSoundSystem();
        AudioHost.SongPlayer = new SongPlayer();
        RtlHost.Files = new LayeredFileSystem(Path.Combine(_directory, "root"), userDirectory: Path.Combine(_directory, "user"));
        EngineFixture.Engine.StartupDirectory = Path.Combine(_directory, "root") + Path.DirectorySeparatorChar;
        EngineFixture.SetMap(null);
        EngineFixture.Engine.CloseCampaign();
        EngineClass campaignClass = EngineClass.Of<WorldMapCampaign>();
        if (!EngineFixture.Engine.ClassTable.ContainsKey(campaignClass.ClassId))
        {
            EngineFixture.Engine.RegisterEngineClasses([campaignClass]);
            _registeredCampaign = true;
        }

        EngineFixture.Engine.NewCampaign(WorldMapCampaign.ClassId);
        WorldMapCampaign campaign = EngineFixture.Engine.Campaign!;
        WorldMapCampaignScenario current = Scenario(campaign, id: 10);
        WorldMapCampaignScenario next = Scenario(campaign, id: 11);
        current.SetPath(0, path: next.Id);
        typeof(CampaignScenario).GetField("<FileName>k__BackingField", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(next, value: "missing.hsm");
        campaign.CurrentScenarioId = 0;
        campaign.SelectNextScenario(1);
        campaign.State = state;
        Component owner = new();
        UIContext ui = new(EngineFixture.Engine);
        General general = ui.Add(new General(ui));
        general.Manager = new WindowManager(owner);
        _ = ui.Add(new FileDialogWindow(ui));
        WorldMap world = ui.Add(new WorldMap(ui));
        Fill(world, owner);
        ProgressDialog progress = ui.Add(new ProgressDialog(ui));
        Fill(progress, owner);
        TitleScene title = ui.Add(new TitleScene(ui));
        Fill(title, owner);
        title.Window.Visible = true;
        LegacyApplication.MessageHandler = _ => { };
        return (world, campaign, owner, ui);
    }

    private static WorldMapCampaignScenario Scenario(WorldMapCampaign campaign, int id)
    {
        WorldMapCampaignScenario scenario = new(null) { Holder = EngineFixture.Engine, Id = id };
        scenario.SetOwner(campaign.Scenarios);
        return scenario;
    }

    private static void Fill(object module, Component owner)
    {
        foreach (PropertyInfo property in module.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetSetMethod(nonPublic: true) is null || !typeof(Component).IsAssignableFrom(property.PropertyType) || property.GetValue(module) is not null)
            {
                continue;
            }

            ConstructorInfo constructor = property.PropertyType.GetConstructor([typeof(Component)])
                ?? throw new InvalidOperationException($"{module.GetType().Name}.{property.Name} has no component constructor.");
            _ = property.GetSetMethod(nonPublic: true)!.Invoke(module, parameters: [constructor.Invoke([owner])]);
        }
    }

    private sealed class RecordingSoundSystem : SoundSystem
    {
        internal List<string> SongRequests { get; } = [];

        public override bool PlaySong(string fileName, int fadeOut, int fadeIn, bool loop)
        {
            SongRequests.Add(fileName);
            return true;
        }

        public override bool StopSong() => true;

        public override bool FadeMusicVolume(int volume, int speed) => true;
    }
}

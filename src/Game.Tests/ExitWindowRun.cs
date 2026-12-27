using Aow.Engine;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Game.Audio;
using Aow.Game.Events;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// The exit question, the save window and the two frames between them. A callback called by hand
/// while the question is still open never reaches the save window, which is how issue 714 was missed.
/// </summary>
internal sealed class ExitWindowRun : IDisposable
{
    private readonly SoundSystem? _sound;
    private readonly bool _suppressAi;
    private readonly bool _debug;
    private readonly WorldMapCampaign? _previousCampaign;
    private readonly Component _owner;
    private readonly UIContext _ui;
    private readonly EventHandler<ExecuteEventLogEventArgs> _onEvent;
    private readonly EventHandler<ShowMessageEventArgs> _onWarning;
    private IDisposable? _mapScope;
    private GameMap? _previousHex;
    private bool _registeredCampaign;
    private bool _disposed;
    private WorldMapCampaign? _campaign;

    private ExitWindowRun()
    {
        _sound = AudioHost.SoundSystem;
        _suppressAi = EngineFixture.Engine.Hooks.SuppressAI;
        _debug = EngineFixture.Engine.Registry.GetDebugMode();
        _previousCampaign = EngineFixture.Engine.Campaign;
        _owner = new Component();
        _ui = new UIContext(EngineFixture.Engine);
        // StartupDirectory keeps the Delphi separators. A native combine of that text is not the save folder.
        SaveDirectory = Path.Combine(EngineFixture.Root, "Save");
        _ = Directory.CreateDirectory(SaveDirectory);
        AudioHost.SoundSystem = new MuteSound();
        EngineFixture.Engine.Hooks.SuppressAI = true;
        EngineFixture.Engine.Registry.SetDebugMode(true);
        _onEvent = (_, args) => Show(args);
        _onWarning = (_, args) => Warnings.Add(args.Info.Text);
    }

    public StrategicMap Map { get; private set; } = null!;

    public MessageDialog Message { get; private set; } = null!;

    public FileDialogWindow Dialog { get; private set; } = null!;

    public string SaveDirectory { get; }

    public List<string> Warnings { get; } = [];

    public string Prompt => Message.MessageMemo.Items.Text;

    public bool SaveWindowVisible => Dialog.Window.Visible;

    public static ExitWindowRun Open() => Start(playable: false);

    public static ExitWindowRun OpenPlayable() => Start(playable: true);

    public void UseEmailTurn()
    {
        Map.ConnectionType = PlayerConnectionType.Email;
        Map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Email);
        _ = Directory.CreateDirectory(Path.Combine(EngineFixture.Root, "EmailIn"));
    }

    public void UseCampaign(string fileName)
    {
        GameEngine engine = EngineFixture.Engine;
        EngineClass campaignClass = EngineClass.Of<WorldMapCampaign>();
        if (!engine.ClassTable.ContainsKey(campaignClass.ClassId))
        {
            engine.RegisterEngineClasses([campaignClass]);
            _registeredCampaign = true;
        }

        _campaign = new WorldMapCampaign(null) { Holder = engine, FileName = fileName };
        SetCampaign(engine, campaign: _campaign);
    }

    public void AskToExit()
    {
        Map.SetModified();
        Map.PlayerControl.ExitGame(ExitGameMode.Exit, done: null);
    }

    public void Yes() => Message.YesBtnClick();

    public void No() => Message.NoBtnClick();

    public void CancelQuestion() => Message.CancelBtnClick();

    public void NextFrames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Map.NewFrame();
        }
    }

    public void SaveAs(string name)
    {
        Dialog.SaveFileNameEdit.Text = name;
        Dialog.OpenbutClick();
    }

    public void CloseSave() => Dialog.CloseClick();

    public bool Wrote(string name)
        => File.Exists(Path.Combine(SaveDirectory, name))
            || File.Exists(Path.Combine(EngineFixture.Root, name));

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Map is not null)
        {
            Map.ExecutingEventLog -= _onEvent;
            Map.ShowingMessage -= _onWarning;
        }

        Dialog?.FileDialogWindowDestroy();
        SetCampaign(EngineFixture.Engine, campaign: _previousCampaign);
        _campaign?.Dispose();
        if (_registeredCampaign)
        {
            EngineFixture.Engine.UnregisterEngineClasses([EngineClass.Of<WorldMapCampaign>()]);
        }

        _ui.Dispose();
        _owner.Dispose();
        EngineFixture.Engine.SetHexSpriteMap(_previousHex);
        _mapScope?.Dispose();
        Map?.Dispose();
        AudioHost.SoundSystem = _sound;
        EngineFixture.Engine.Hooks.SuppressAI = _suppressAi;
        EngineFixture.Engine.Registry.SetDebugMode(_debug);
    }

    private static ExitWindowRun Start(bool playable)
    {
        ExitWindowRun run = new();
        try
        {
            run.Build(playable);
            return run;
        }
        catch
        {
            run.Dispose();
            throw;
        }
    }

    private void Build(bool playable)
    {
        GameEngine engine = EngineFixture.Engine;
        _ = _ui.Add(new General(_ui));
        Message = _ui.Add(new MessageDialog(_ui));
        DialogControls.Fill(Message, owner: _owner);
        Message.Window.Hidden += (_, _) => Message.DlgHide();
        Dialog = _ui.Add(new FileDialogWindow(_ui));
        DialogControls.Fill(Dialog, owner: _owner);
        Dialog.Window.Hidden += (_, _) => Dialog.FileDialogHide();
        Dialog.FileDialogWindowCreate();
        Map = playable ? ReadPlayableMap(engine) : new StrategicMap(null, holder: engine);
        _mapScope = EngineFixture.UseMap(Map);
        // SaveHsm writes the hex-sprite map. The strategic slot alone leaves that write as a no-op.
        _previousHex = engine.HexSpriteMap;
        engine.SetHexSpriteMap(Map);
        Map.ExecutingEventLog += _onEvent;
        Map.ShowingMessage += _onWarning;
        Map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Local);
        Map.Status |= HexSpriteMapStatuses.Activated;
        // Fill builds the windows without the layout, and a control starts visible. Hide them, as the
        // layout does, until an event shows them.
        Message.Window.Visible = false;
        Dialog.Window.Visible = false;
    }

    private StrategicMap ReadPlayableMap(GameEngine engine)
    {
        string path = Path.Combine(SaveDirectory, "running.oasg");
        File.WriteAllBytes(path, bytes: GameFiles.Write(PlayableDocument()));
        FileOutcome<GameFileTree> opened = FileBoundary.Open(path, profile: GameProfile.WorldMap);
        GameFileTree tree = opened is FileOutcome<GameFileTree>.Worked { Value: var value }
            ? value
            : throw new InvalidOperationException(opened.Refusal?.ToString() ?? "The playable map did not open.");
        StrategicMap map = (StrategicMap)engine.CreateEngineObject(tree.ClassId, owner: engine);
        engine.ReadTree(tree, objectValue: map, progress: null, preview: false);
        return map;
    }

    private static JsonObject PlayableDocument()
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

    private void Show(ExecuteEventLogEventArgs args)
    {
        switch (args.Info.Log)
        {
            case MessageEventLog message:
                MessageDialog.ShowMessageEvent(Message, eventValue: message, done: args.Info.Done);
                break;
            case SaveGameEventLog save:
                FileDialogWindow.ShowSaveGameEvent(Dialog, eventValue: save, done: args.Info.Done);
                break;
            default:
                args.Info.Done?.Invoke(args.Info.Log);
                break;
        }
    }

    private static void SetCampaign(GameEngine engine, WorldMapCampaign? campaign)
    {
        System.Reflection.PropertyInfo property = typeof(GameEngine).GetProperty(nameof(GameEngine.Campaign))
            ?? throw new InvalidOperationException(nameof(GameEngine.Campaign));
        property.SetValue(engine, value: campaign);
    }

    private sealed class MuteSound : SoundSystem
    {
        public override bool SfxEnabled => false;

        public override bool MusicEnabled => false;

        public override int MusicVolume => 0;

        public override bool FadeMusicVolume(int volume, int speed)
        {
            _ = volume;
            _ = speed;
            return true;
        }

        public override bool SetMusicVolume(int volume)
        {
            _ = volume;
            return true;
        }

        public override bool PlaySong(string fileName, int fadeOut, int fadeIn, bool loop)
        {
            _ = fileName;
            _ = fadeOut;
            _ = fadeIn;
            _ = loop;
            return true;
        }

        public override bool StopSong() => true;
    }
}

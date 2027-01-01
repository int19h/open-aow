// Translated from aowSetupEvents.pas.
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

public sealed partial class SetupEvents(UIContext ui) : UIModule(ui), ISetupHost
{
    // InitializeComponent sets every layout member before the module runs.
    public GDPlay DirectPlay { get; set; } = null!;
    public SetupControl SetupControl { get; set; } = null!;

    public bool LobbyGame { get; }

    // aowSetupEvents.pas:61
    public void ClearChat()
    {
        UI.ChatWindow.ChatMemo.Items.Clear();
        UI.ChatWindow.ChatEdit.Text = "";
    }

    // aowSetupEvents.pas:67
    public void UpdateChatPlayers()
    {
        UI.ChatWindow.PlayerList.Items.Clear();
        string allPlayers = UI.Engine.TranslateResourceString(s_allPlayersText);
        _ = UI.ChatWindow.PlayerList.Items.AddObject(allPlayers, item: null);
        if (UI.Engine.StrategicMapOrNull is not null)
        {
            for (int playerIndex = 1, last = UI.Engine.StrategicMap.Players.Count - 1; playerIndex <= last; playerIndex++)
            {
                StrategicMap strategicMap = UI.Engine.StrategicMap;
                if (playerIndex != PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) && strategicMap.Players[playerIndex].Status != PlayerStatus.Terminated && strategicMap.PlayerCommunicator.PlayerCommunicationControl.Players[playerIndex].ConnectionMode == ConnectionMode.Remote)
                {
                    PlayerCommunicationSettings? player = strategicMap.PlayerCommunicator.PlayerCommunicationControl.Players[playerIndex];
                    Player? playerLeader = strategicMap.Players[playerIndex];
                    // Every player above the independents has a leader, and a leader that fell stays with his player.
                    _ = UI.ChatWindow.PlayerList.Items.AddObject(playerLeader.Leader!.HeroName, item: IntToObject(player.SystemId));
                    UI.ChatWindow.PlayerList.Selected = 0;
                }
            }
        }
    }

    // aowSetupEvents.pas:84
    public void UpdatePlayerName(string name)
    {
        if (SetupControl.IsRemote && DirectPlay.Connected)
        {
            DirectPlay.PlayerName = name;
        }
    }

    // aowSetupEvents.pas:90
    public void StartGame()
    {
        UI.SynchronizeDialog.Window.Visible = false;
        UI.ScenarioSetup.CloseSetup();
        General.StartGame(UI.General);
        if (DirectPlay.Connected)
        {
            ClearChat();
            UpdateChatPlayers();
        }
    }

    // aowSetupEvents.pas:111
    public void DPlayFileStartMessage(int id, string name, int byteCount, in byte response)
    {
        UI.ProgressDialog.StatusLabel.Text = PortMessage.Format(PortText.FileProgress, arguments: [0, byteCount / 1_000]);
        UI.ProgressDialog.TitleLabel.Text = PortMessage.Translate(PortText.ReceivingFile);
        UI.ProgressDialog.ProgressBar.Max = byteCount;
        UI.ProgressDialog.ProgressBar.Position = 0;
    }

    // aowSetupEvents.pas:119
    public void DPlayFileDoneMessage(int id, GDFile fileData)
        /* TODO: Implement aowDPlayComp.FData in the platform or editor service. */
        => throw new NotImplementedException();

    // aowSetupEvents.pas:125
    public void DPlayFileProgressMessage(int id, int position, int byteCount)
    {
        if (position > UI.ProgressDialog.ProgressBar.Position)
        {
            UI.ProgressDialog.StatusLabel.Text = PortMessage.Format(PortText.FileProgress, arguments: [position / 1_000, byteCount / 1_000]);
            UI.ProgressDialog.ProgressBar.Position = position;
        }
    }

    // aowSetupEvents.pas:134
    public void DPlayChatMessage(string message, in int toId, in int fromId)
    {
        if (UI.ScenarioSetup.ScenarioSetupPanel.Visible)
        {
            _ = UI.ScenarioSetup.ChatMemo.Items.Add(message);
            UI.ScenarioSetup.ChatScrollPending = true;
        }
        else
        {
            _ = UI.ChatWindow.ChatMemo.Items.Add(message);
            UI.TaskBar.ChatFlash = TaskBar.ChatFlashFrames;
            UI.ChatWindow.ScrollPending = true;
            _ = AudioPlayback.PlaySample("SFX\\EVENTS\\CHAT.WAV");
        }
    }

    // aowSetupEvents.pas:170
    public void DPlayEjected()
    {
        if (UI.ScenarioSetup.ScenarioSetupPanel.Visible)
        {
            UI.ScenarioSetup.ExitGameClick();
            MessageDialog.ResetMessageDialog(UI.MessageDialog);
            string warning = UI.Engine.TranslateResourceString(GameText.WarningText);
            UI.MessageDialog.TitleLabel.Text = warning;
            _ = UI.MessageDialog.MessageMemo.Items.Add("");
            string youWereEjectedByTheHost = UI.Engine.TranslateResourceString(s_youWereEjectedByHostText);
            _ = UI.MessageDialog.MessageMemo.Items.Add(youWereEjectedByTheHost);
            UI.MessageDialog.OKPanel.Visible = true;
            UI.MessageDialog.Window.Visible = true;
        }
    }

    // aowSetupEvents.pas:184
    public void DPlayPingMessage(int pingMilliseconds, int player)
    {
        if (UI.ScenarioSetup.ScenarioSetupPanel.Visible)
        {
            UI.ScenarioSetup.PingList.IsDrawn = false;
        }
    }

    // aowSetupEvents.pas:189
    public void CustomizeLeader(CustomizeLeaderControl control)
    {
        UI.ScenarioSetup.ScenarioSetupPanel.Visible = false;
        try
        {
            UI.LeaderSetupWindow.Execute(control);
        }
        catch
        {
            // Without the leader window the setup screen comes back, or the screen has no button left.
            UI.ScenarioSetup.ScenarioSetupPanel.Visible = true;
            throw;
        }
    }

    // aowSetupEvents.pas:195
    public void LoadMap(string fileName)
    {
        string shownFileName = ExtractFileName(fileName);
        string loadingText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_loadingFormat), arguments: [shownFileName]);
        UI.ProgressDialog.TitleLabel.Text = loadingText;
        UI.ProgressDialog.StatusLabel.Text = "";
        UI.ProgressDialog.ProgressBar.Position = 0;
        UI.ProgressDialog.ProgressBar.Max = General.ProgressBarScale;
        UI.ProgressDialog.Window.Visible = true;
        int previousOverlay = UI.General.Manager.PendingOverlayPriority;
        UI.General.Manager.OverlayPriority = WindowManager.LoadOverlayPriority;

        bool loaded = false;
        bool isFromStream = SetupControl.Stream.Length != 0;
        List<DroppedObject> dropped = [];
        (GameMap? Map, FileLogRecord? Record) beside = default;
        try
        {
            beside = General.ReadWhileWindowsAreHeld(UI.General, read: () => isFromStream
                ? UI.Engine.ReadDetachedMap(SetupControl.Stream, dropped: dropped, fileName: fileName, progress: (_, message, progression) => UI.General.MapProgress(message, progression))
                : UI.Engine.ReadGameBeside(fileName, progress: (_, message, progression) => UI.General.MapProgress(message, progression), profile: GameProfile.WorldMap, dropped: dropped));
            loaded = beside.Map is not null;
            if (loaded && !SetupControl.Settings.CustomizeLeaders)
            {
                _ = AudioHost.SongPlayer.Stop(false);
                AudioHost.SongPlayer.Songs.Clear();
                _ = (AudioHost.SoundSystem?.FadeMusicVolume(0, speed: 1));
            }

            if (beside.Map is not null)
            {
                UI.Engine.InstallReadMap(beside.Map);
                if (isFromStream)
                {
                    UI.Engine.StrategicMap.FileName = Combine(Combine(UI.Engine.StartupDirectory, name: "Save"), name: shownFileName);
                }
            }
        }
        finally
        {
            UI.General.Manager.OverlayPriority = loaded ? 0 : previousOverlay;
            UI.ProgressDialog.Window.Visible = false;
        }

        General.ShowDeferredUserMessages(UI.General);
        General.ReportDroppedObjects(UI.General, name: fileName, dropped: dropped);

        if (loaded)
        {
            SetupControl.ReportMapLoaded();
        }
        else
        {
            UI.FileDialogWindow.PresentLoadFailure(fileName, recorded: beside.Record);
        }
    }

    // aowSetupEvents.pas:225
    public void SetupControlSettingChanged() => ScenarioSetup.UpdateScenarioSetup(UI.ScenarioSetup);

    // aowSetupEvents.pas:228
    public void EjectPlayer(int remoteId)
        /* TODO: Implement aowDPlayComp.EjectPlayer in the platform or editor service. */
        => throw new NotImplementedException();

    // aowSetupEvents.pas:231
    public void DPlayMessage(object data, in int byteCount, in int toId, in int fromId)
    {
        if (SetupControl.Status.Contains(SetupStatuses.Busy))
        {
            SetupControl.DataReceived(data, byteCount: byteCount, senderId: fromId);
        }

        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null && strategicMap.Status.Contains(HexSpriteMapStatuses.Activated))
        {
            if (strategicMap.PlayerCommunicator.PlayerCommunicationControl is RemotePlayerCommunicationControl remote)
            {
                remote.DataReceived(data, byteCount: byteCount, systemId: fromId);
            }
        }
    }

    // aowSetupEvents.pas:239
    public void Synchronize()
    {
        UI.General.Manager.Aligned = false;
        UI.ScenarioSetup.ScenarioSetupPanel.Visible = false;
        if (SetupControl.IsRemote)
        {
            UI.SynchronizeDialog.Window.Visible = true;
        }
    }

    // aowSetupEvents.pas:249
    public void CloseIncompatibleSession(int majorVersion, int minorVersion)
        /* TODO: Implement aowDPlayComp.CloseSession in the platform or editor service. */
        => throw new NotImplementedException();

    // aowSetupEvents.pas:263
    public void DPlaySessionLost()
        /* TODO: Implement aowDPlayComp.DisConnect in the platform or editor service. */
        => throw new NotImplementedException();

    // aowSetupEvents.pas:282
    public void SetupControlSendingMaps()
    {
        UI.General.Manager.OverlayPriority = WindowManager.LoadOverlayPriority;
        UI.ProgressDialog.Window.Visible = true;
        UI.ProgressDialog.TitleLabel.Text = PortMessage.Translate(PortText.TransferringFiles);
        UI.ProgressDialog.StatusLabel.Text = PortMessage.Translate(PortText.PleaseWait);
        UI.ProgressDialog.ProgressBar.Position = 0;
    }

    // aowSetupEvents.pas:291
    public void DPlayMessageError() => UI.Engine.StrategicMapOrNull?.PlayerConnectionLost();

    public void SendFailed() => DPlayMessageError();

    // aowSetupEvents.pas:299
    public void DPlayDestroyPlayer(int id, int numberPlayers)
    {
        if (UI.ScenarioSetup.SetupControlOrNull is not null)
        {
            if (UI.ScenarioSetup.SetupControl.IsHost)
            {
                UI.ScenarioSetup.SetupControl.DisconnectPlayer(id);
            }
        }

        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null && strategicMap.PlayerCommunicator.PlayerCommunicationControlOrNull is not null)
        {
            sbyte player = (sbyte)strategicMap.PlayerCommunicator.PlayerCommunicationControl.IndexOfSystemId(id);
            if (player != -1)
            {
                if (strategicMap.Players.FindPlayer(player) is not null)
                {
                    if (strategicMap.Players[player].Status == PlayerStatus.Playing)
                    {
                        strategicMap.PlayerDisconnected(PlayerId.FromOriginal(player));
                    }

                    UpdateChatPlayers();
                }
            }
        }
    }

    private static readonly string s_allPlayersText = "All players";

    private static readonly string s_loadingFormat = "Loading: %s...";

    private static readonly string s_youWereEjectedByHostText = "You were ejected by the host.";

    private static readonly Guid s_applicationGuid = new("3205D060-4FF5-11D3-811F-0050042E6D24");

    internal static bool StartLobby(SetupEvents events)
        /* TODO: Implement aowDPlayComp.CheckLobby in the platform or editor service. */
        => throw new NotImplementedException();

}

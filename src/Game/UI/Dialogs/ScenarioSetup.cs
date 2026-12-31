// Translated from AoWScenSetup.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// map-validation delay. setup control. ping delay. chat scroll pending
public sealed partial class ScenarioSetup(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Memo ChatMemo { get; private set; } = null!;
    public VerticalScrollBar ChatScrollBar { get; private set; } = null!;
    public Edit ChatEdit { get; private set; } = null!;
    public ListBox PlayerList { get; private set; } = null!;
    public Button PickScenarioButton { get; private set; } = null!;
    public Button StartButton { get; private set; } = null!;
    public Panel ScenarioSetupPanel { get; private set; } = null!;
    public Image Side1PlayerIcon { get; private set; } = null!;
    public ComboBox Side1PlayerComboBox { get; private set; } = null!;
    public HorizontalScrollBar TurnTimeSlider { get; private set; } = null!;
    public Label TurnTimeValueLabel { get; private set; } = null!;
    public HorizontalScrollBar TurnsSlider { get; private set; } = null!;
    public Label TurnsValueLabel { get; private set; } = null!;
    public ComboBox PlayModeComboBox { get; private set; } = null!;
    public Label Side1InfoLabel { get; private set; } = null!;
    public ComboBox Side1BehaviorComboBox { get; private set; } = null!;
    public ComboBox Side3BehaviorComboBox { get; private set; } = null!;
    public Image Side3PlayerIcon { get; private set; } = null!;
    public Label Side3PlayerLabel { get; private set; } = null!;
    public ComboBox Side3PlayerComboBox { get; private set; } = null!;
    public Label Side3InfoLabel { get; private set; } = null!;
    public ComboBox Side2BehaviorComboBox { get; private set; } = null!;
    public Image Side2PlayerIcon { get; private set; } = null!;
    public Label Side2InfoLabel { get; private set; } = null!;
    public ComboBox Side2PlayerComboBox { get; private set; } = null!;
    public Label Side2PlayerLabel { get; private set; } = null!;
    public Label Side4InfoLabel { get; private set; } = null!;
    public Label Side4PlayerLabel { get; private set; } = null!;
    public ComboBox Side4PlayerComboBox { get; private set; } = null!;
    public Image Side4PlayerIcon { get; private set; } = null!;
    public Image Side5PlayerIcon { get; private set; } = null!;
    public ComboBox Side5PlayerComboBox { get; private set; } = null!;
    public ComboBox Side5BehaviorComboBox { get; private set; } = null!;
    public Label Side5InfoLabel { get; private set; } = null!;
    public Label Side5PlayerLabel { get; private set; } = null!;
    public ComboBox Side6BehaviorComboBox { get; private set; } = null!;
    public Image Side6PlayerIcon { get; private set; } = null!;
    public Label Side6PlayerLabel { get; private set; } = null!;
    public ComboBox Side6PlayerComboBox { get; private set; } = null!;
    public Label Side6InfoLabel { get; private set; } = null!;
    public ComboBox Side7BehaviorComboBox { get; private set; } = null!;
    public Image Side7PlayerIcon { get; private set; } = null!;
    public Label Side7PlayerLabel { get; private set; } = null!;
    public ComboBox Side7PlayerComboBox { get; private set; } = null!;
    public Label Side7InfoLabel { get; private set; } = null!;
    public Label Side8InfoLabel { get; private set; } = null!;
    public Label Side8PlayerLabel { get; private set; } = null!;
    public ComboBox Side8BehaviorComboBox { get; private set; } = null!;
    public ComboBox Side8PlayerComboBox { get; private set; } = null!;
    public Image Side8PlayerIcon { get; private set; } = null!;
    public Image Side9PlayerIcon { get; private set; } = null!;
    public ComboBox Side9PlayerComboBox { get; private set; } = null!;
    public ComboBox Side9BehaviorComboBox { get; private set; } = null!;
    public Label Side9InfoLabel { get; private set; } = null!;
    public Label Side9PlayerLabel { get; private set; } = null!;
    public ComboBox Side10BehaviorComboBox { get; private set; } = null!;
    public Image Side10PlayerIcon { get; private set; } = null!;
    public Label Side10PlayerLabel { get; private set; } = null!;
    public ComboBox Side10PlayerComboBox { get; private set; } = null!;
    public Label Side10InfoLabel { get; private set; } = null!;
    public ComboBox Side11BehaviorComboBox { get; private set; } = null!;
    public Image Side11PlayerIcon { get; private set; } = null!;
    public Label Side11PlayerLabel { get; private set; } = null!;
    public ComboBox Side11PlayerComboBox { get; private set; } = null!;
    public Label Side11InfoLabel { get; private set; } = null!;
    public Label Side12InfoLabel { get; private set; } = null!;
    public Label Side12PlayerLabel { get; private set; } = null!;
    public ComboBox Side12BehaviorComboBox { get; private set; } = null!;
    public ComboBox Side12PlayerComboBox { get; private set; } = null!;
    public Image Side12PlayerIcon { get; private set; } = null!;
    public ComboBox PreferredRaceComboBox { get; private set; } = null!;
    public Label PreferredRaceLabel { get; private set; } = null!;
    public CheckBox CustomizeLeadersCheckBox { get; private set; } = null!;
    public Label CustomizeLeadersLabel { get; private set; } = null!;
    public Button EjectButton { get; private set; } = null!;
    public ComboBox Side4BehaviorComboBox { get; private set; } = null!;
    public Panel Side1FogPanel { get; private set; } = null!;
    public Label Side1PlayerLabel { get; private set; } = null!;
    public Panel Side2FogPanel { get; private set; } = null!;
    public Panel Side3FogPanel { get; private set; } = null!;
    public Panel Side4FogPanel { get; private set; } = null!;
    public Panel Side8FogPanel { get; private set; } = null!;
    public Panel Side7FogPanel { get; private set; } = null!;
    public Panel Side6FogPanel { get; private set; } = null!;
    public Panel Side5FogPanel { get; private set; } = null!;
    public Panel Side12FogPanel { get; private set; } = null!;
    public Panel Side11FogPanel { get; private set; } = null!;
    public Panel Side10FogPanel { get; private set; } = null!;
    public Panel Side9FogPanel { get; private set; } = null!;
    public ListBox PreferredRaceList { get; private set; } = null!;
    public ListBox PingList { get; private set; } = null!;
    public VerticalScrollBar PlayerListScrollBar { get; private set; } = null!;
    public Panel SettingsFogPanel { get; private set; } = null!;
    public CheckBox ExplorationCheckBox { get; private set; } = null!;
    public Label ScenarioLabel { get; private set; } = null!;
    public Label HostNameLabel { get; private set; } = null!;
    public Label PlayerNameLabel { get; private set; } = null!;
    public Label FileNameLabel { get; private set; } = null!;
    public Button MakeHostButton { get; private set; } = null!;
    public Panel RestartSettingsFogPanel { get; private set; } = null!;
    public Image ChatFogImage { get; private set; } = null!;
    public CheckBox LeadersOnMapCheckBox { get; private set; } = null!;
    public CheckBox AlliedVictoryCheckBox { get; private set; } = null!;
    public Label AlliedVictoryLabel { get; private set; } = null!;
    public ComboBox TacticalCombatComboBox { get; private set; } = null!;
    public Label TacticalCombatLabel { get; private set; } = null!;
    public CheckBox AlwaysViewTacticalCombatCheckBox { get; private set; } = null!;
    public Label AlwaysViewTacticalCombatLabel { get; private set; } = null!;

    // The setup of the new game that the open screen shows. Execute sets it and CloseSetup clears it.
    [AllowNull]
    public SetupControl SetupControl { get; set; }

    public SetupControl? SetupControlOrNull => SetupControl;

    public bool ChatScrollPending { get; set; }

    // AoWScenSetup.pas:526
    public void Execute(SetupControl control)
    {
        SetupControl = control;
        UI.TitleWindow.MainWindow.Visible = true;
        ScenarioSetupPanel.Visible = true;
        ChatMemo.Items.Clear();
        ChatEdit.Text = "";
        bool remote = SetupControl.IsRemote;
        ChatFogImage.Visible = !remote;
        ChatMemo.CaptureInput = remote;
        ChatEdit.CaptureInput = remote;
        if (SetupControl.IsHost && IsEmpty(SetupControl.Settings.MapName))
        {
            PickMap();
        }

        if (SetupControl.IsRemote)
        {
            TacticalCombatComboBox.Visible = true;
            TacticalCombatLabel.Visible = true;
            TacticalCombatComboBox.Items.Clear();
            for (TacticalCombatAvailability availability = TacticalCombatAvailability.Never; availability <= TacticalCombatAvailability.Always; availability++)
            {
                string tacticalBattleAvailability = UI.Engine.TranslateResourceString(TacticalCombatAvailabilityTexts[(int)availability]);
                _ = TacticalCombatComboBox.Items.AddObject(tacticalBattleAvailability, item: IntToObject((int)availability));
            }
        }
        else
        {
            TacticalCombatComboBox.Visible = false;
            TacticalCombatLabel.Visible = false;
        }

        if (SetupControl.Settings.ConnectionType == PlayerConnectionType.Email)
        {
            CustomizeLeadersLabel.TextColor = Color.Gray;
            CustomizeLeadersCheckBox.CaptureInput = false;
            PlayModeComboBox.Items.Clear();
            string classic = UI.Engine.TranslateResourceString(GameText.ClassicText);
            _ = PlayModeComboBox.Items.AddObject(classic, item: IntToObject((int)PlayMode.Turn));
        }
        else
        {
            CustomizeLeadersLabel.TextColor = AlliedVictoryLabel.TextColor;
            CustomizeLeadersCheckBox.CaptureInput = true;
            PlayModeComboBox.Items.Clear();
            string simultaneous = UI.Engine.TranslateResourceString(GameText.SimultaneousText);
            _ = PlayModeComboBox.Items.AddObject(simultaneous, item: IntToObject((int)PlayMode.Simultaneous));
            string classic = UI.Engine.TranslateResourceString(GameText.ClassicText);
            _ = PlayModeComboBox.Items.AddObject(classic, item: IntToObject((int)PlayMode.Turn));
        }

        bool condition = AudioHost.SongPlayer.CurrentIndex == -1;
        if (!condition)
        {
            int count = AudioHost.SongPlayer.Songs.Count;
            condition = AudioHost.SongPlayer.CurrentIndex >= count;
        }

        if (condition || AudioHost.SongPlayer.Songs[AudioHost.SongPlayer.CurrentIndex] != "SONGS\\TITLE.IT")
        {
            AudioHost.SongPlayer.Songs.Clear();
            _ = AudioHost.SongPlayer.Songs.Add("SONGS\\TITLE.IT");
            _ = AudioHost.SongPlayer.Play(0);
        }

        UpdateScenarioSetup(this);
    }

    // AoWScenSetup.pas:579
    public void CloseSetup()
    {
        ScenarioSetupPanel.Visible = false;
        SetupControl = null;
    }

    // AoWScenSetup.pas:584
    public void PickMap()
    {
        UI.FileDialogWindow.Mode = FileDialogMode.SelectMap;
        UI.FileDialogWindow.Window.Visible = true;
    }

    // AoWScenSetup.pas:257
    public void ExitGameClick()
    {
        try
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            if (SetupControl.IsRemote)
            {
                if (SetupControl.IsHost)
                {
                    SetupSettings settings = SetupControl.Settings;
                    int remotePlayerIndex = settings.RemotePlayers.FindIndex(
                        settings.HostRemoteId,
                        match: static (sought, player) => player.RemoteId != sought);
                    if (remotePlayerIndex >= 0)
                    {
                        SetupControl.SetHostRemoteId(settings.RemotePlayers[remotePlayerIndex].RemoteId);
                    }
                }

                if (UI.SetupEvents.DirectPlay.Connected)
                {
                    UI.SetupEvents.DirectPlay.CloseSession();
                }
            }

            UI.SetupEvents.DirectPlay.DisConnect();
            CloseSetup();
            if (UI.SetupEvents.LobbyGame)
            {
                _ = GameHost.MainForm.CloseRequested();
            }
            else
            {
                UI.MultiWindow.Execute("");
            }
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    // AoWScenSetup.pas:281
    public void ChatEditReturn()
        /* TODO: Implement aowDPlayComp.PlayerName in the platform or editor service. */
        => throw new NotImplementedException();

    // AoWScenSetup.pas:295
    public void PlayerListDrawItem(in Rect drawRectangle, int drawItem, ref readonly LockedSurface lockedSurface)
    {
        if (drawItem < PlayerList.Items.Count)
        {
            object? objectValue = PlayerList.Items.Objects[drawItem];
            int remotePlayerIndex = SetupControl.Settings.RemotePlayers.IndexOfRemoteId(ObjectToInt(objectValue));
            if (remotePlayerIndex != -1)
            {
                if (SetupControl.Settings.RemotePlayers[remotePlayerIndex].MapValidation == MapValidationInfo.Invalid)
                {
                    UI.Fonts.Age8Shadow.Color = Color.Red;
                    UI.Fonts.Age8Shadow.SetText(drawRectangle.Right - 8, drawRectangle.Top + 4, text: "X", lockedSurface);
                }
                else
                {
                    if (SetupControl.Settings.RemotePlayers[remotePlayerIndex].MapValidation == MapValidationInfo.InvalidMap)
                    {
                        UI.Fonts.Age8Shadow.Color = Color.Green;
                        UI.Fonts.Age8Shadow.SetText(drawRectangle.Right - 8, drawRectangle.Top + 4, text: "X", lockedSurface);
                    }
                }
            }
        }
    }

    // AoWScenSetup.pas:358
    public void PickScenarioBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        PickMap();
    }

    // AoWScenSetup.pas:364
    public void PreferredRaceCBChange()
    {
        if (PreferredRaceComboBox.Selected >= 0)
        {
            object? objectValue = PreferredRaceComboBox.Items.Objects[PreferredRaceComboBox.Selected];
            SetupControl.SetPreferredRace(ObjectToInt(objectValue).TruncateToByte());
        }
    }

    // AoWScenSetup.pas:370
    public void StartBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (SetupControl.Settings.ConnectionType == PlayerConnectionType.Email)
        {
            UI.EmailGameSettingsDialog.Execute(SetupControl);
        }
        else
        {
            GameHost.DeferredSetupAction = DeferredSetupAction.PlayerSetupDone;
        }
    }

    // AoWScenSetup.pas:378
    public void EjectBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (PlayerList.Selected > -1)
        {
            object? objectValue = PlayerList.Items.Objects[PlayerList.Selected];
            SetupControl.EjectPlayer(ObjectToInt(objectValue));
        }
    }

    // AoWScenSetup.pas:385
    public void MakeHostBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (PlayerList.Selected > -1)
        {
            object? objectValue = PlayerList.Items.Objects[PlayerList.Selected];
            SetupControl.SetHostRemoteId(ObjectToInt(objectValue));
        }
    }

    // AoWScenSetup.pas:392
    public void PlayerListSBChange()
    {
        PlayerList.ListOffset = PlayerListScrollBar.Position;
        PingList.ListOffset = PlayerListScrollBar.Position;
        PreferredRaceList.ListOffset = PlayerListScrollBar.Position;
    }

    // AoWScenSetup.pas:399
    public void PlayerListChange(ListBox sender) => SelectPlayer(sender.Selected);

    // AoWScenSetup.pas:404
    public void TurnTimeSlChange()
    {
        SetupControl.SetTurnTimeLimitation(TurnTimeSlider.Position);
        UpdateTurnTime();
    }

    // AoWScenSetup.pas:415
    public void TurnsSlChange()
    {
        if (TurnsSlider.Position == 0)
        {
            SetupControl.SetTurnLimitation(TurnsSlider.Position);
        }
        else
        {
            SetupControl.SetTurnLimitation(TurnsSlider.Position * TurnsPerLimitStep);
        }

        UpdateTurnLimit();
    }

    // AoWScenSetup.pas:422
    public void PlayModeCBChange()
    {
        object? objectValue = PlayModeComboBox.Items.Objects[PlayModeComboBox.Selected];
        // Execute puts these two modes and no other into the box.
        SetupControl.SetPlayMode(ObjectToInt(objectValue) switch
        {
            (int)PlayMode.Turn => PlayMode.Turn,
            (int)PlayMode.Simultaneous => PlayMode.Simultaneous,
            _ => throw new InvalidOperationException("The box holds an unknown play mode"),
        });
        UI.TitleWindow.MainWindow.IsDrawn = false;
    }

    // AoWScenSetup.pas:428
    public void SidePlayerComboBoxChange(ComboBox sender, int slot)
    {
        ComboBox combo = sender;
        string item = combo.Items[combo.Selected];
        if (SetupControl.PlayerNameToPlayerId(item) is { } behavior)
        {
            int indexOfRace = SetupControl.Settings.IndexOfRace(slot.TruncateToByte());
            SetupControl.SetPlayerId(indexOfRace, behavior, isForced: true);
        }

        UI.TitleWindow.MainWindow.IsDrawn = false;
    }

    // AoWScenSetup.pas:437
    public void SideBehaviorComboBoxChange(ComboBox sender, int slot)
    {
        ComboBox control = sender;
        int indexOfRace = SetupControl.Settings.IndexOfRace(slot.TruncateToByte());
        SetupControl.SetPlayerBehavior(indexOfRace, behaviorMode: (byte)control.Selected);
        UI.TitleWindow.MainWindow.IsDrawn = false;
    }

    // AoWScenSetup.pas:444
    public void LeadersOnMapCBChange(CheckBox sender)
    {
        SetupControl.SetLeadersOnMap(LeadersOnMapCheckBox.Checked);
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWScenSetup.pas:450
    public void CustomizeLeadersChange(CheckBox sender)
    {
        SetupControl.SetCustomizeLeaders(CustomizeLeadersCheckBox.Checked);
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWScenSetup.pas:456
    public void AlliedVictoryCBChange(CheckBox sender)
    {
        SetupControl.SetAlliedVictory(AlliedVictoryCheckBox.Checked);
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWScenSetup.pas:462
    public void ExplorationChange(CheckBox sender)
    {
        SetupControl.SetExplorationEnabled(ExplorationCheckBox.Checked);
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWScenSetup.pas:468
    public void AlwaysViewTCCBChange() => SetupControl.SetAlwaysViewTacticalBattle(AlwaysViewTacticalCombatCheckBox.Checked);

    // AoWScenSetup.pas:483
    public void ChatSBUpdate()
    {
        if (ChatScrollPending)
        {
            ChatScrollBar.Position = ChatScrollBar.Max + 1 - ChatScrollBar.NumberVisible;
            ChatScrollPending = false;
        }
    }

    // AoWScenSetup.pas:492
    public void TacticalCombatCBChange()
    {
        object? objectValue = TacticalCombatComboBox.Items.Objects[TacticalCombatComboBox.Selected];
        SetupControl.SetTacticalBattleAvailability(ObjectToInt(objectValue) switch
        {
            0 => TacticalCombatAvailability.Never,
            1 => TacticalCombatAvailability.BetweenHumans,
            2 => TacticalCombatAvailability.Always,
            _ => TacticalCombatAvailability.BetweenHumans,
        });
    }

    // AoWScenSetup.pas:498
    public void UpdateTurnTime()
    {
        if (TurnTimeSlider.Position == 0)
        {
            string noTimer = UI.Engine.TranslateResourceString(s_noTimerText);
            TurnTimeValueLabel.Text = LowerCase(noTimer);
        }
        else
        {
            string format = AbilityRules.Format(UI.Engine.TranslateResourceString(s_minutesFormat), arguments: [TurnTimeSlider.Position.ToString(CultureInfo.InvariantCulture)]);
            TurnTimeValueLabel.Text = format;
        }
    }

    /// <summary>One step of the turn slider.</summary>
    private const int TurnsPerLimitStep = 10;

    // AoWScenSetup.pas:504
    public void UpdateTurnLimit()
    {
        if (TurnsSlider.Position == 0)
        {
            string noLimit = UI.Engine.TranslateResourceString(s_noLimitText);
            TurnsValueLabel.Text = LowerCase(noLimit);
        }
        else
        {
            string format = AbilityRules.Format(LowerCase(UI.Engine.TranslateResourceString(GameText.TurnsFormat)), arguments: [(TurnsSlider.Position * TurnsPerLimitStep).ToString(CultureInfo.InvariantCulture)]);
            TurnsValueLabel.Text = format;
        }
    }

    // AoWScenSetup.pas:510
    public void SelectPlayer(int index)
    {
        if (index >= 0 && index < PlayerList.Items.Count)
        {
            PlayerList.Selected = index;
            PingList.Selected = index;
            PreferredRaceList.Selected = index;
            bool condition = SetupControl.IsHost && ObjectToInt(PlayerList.Items.Objects[PlayerList.Selected]) != SetupControl.RemotePlayer.RemoteId;
            EjectButton.Visible = condition;
            object? objectValue = PlayerList.Items.Objects[PlayerList.Selected];
            bool canSetHostRemoteId = SetupControl.CanSetHostRemoteId(ObjectToInt(objectValue));
            MakeHostButton.Visible = canSetHostRemoteId;
        }
        else
        {
            PlayerList.Selected = -1;
            PingList.Selected = -1;
            PreferredRaceList.Selected = -1;
            EjectButton.Visible = false;
            MakeHostButton.Visible = false;
        }
    }

    // The original fills this table from resource strings in its package initialization (AoWEPACK.dpl InitResStrings table, slots 558E8234 to 558E823C).
    internal static ImmutableArray<string> TacticalCombatAvailabilityTexts { get; } = ["Never", "Between Humans", "Always"];

    private static readonly string s_noLimitText = "No Limit";

    private static readonly string s_noTimerText = "No Timer";

    private static readonly string s_minutesFormat = "%s minutes";

    internal static void UpdateScenarioSetup(ScenarioSetup setup)
    {
        if (setup.SetupControlOrNull is not null)
        {
            SetupControl control = setup.SetupControl;
            setup.PlayerList.Items.Clear();
            setup.PingList.Items.Clear();
            setup.PreferredRaceList.Items.Clear();
            for (int i = 0, last = control.Settings.RemotePlayers.Count - 1; i <= last; i++)
            {
                RemotePlayer player = control.Settings.RemotePlayers[i];
                _ = setup.PlayerList.Items.AddObject(player.Name, item: IntToObject(player.RemoteId));
                if (player.PreferredRace is { } race)
                {
                    string raceNamesPlural = setup.UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[(sbyte)race]);
                    _ = setup.PreferredRaceList.Items.Add(raceNamesPlural);
                }
                else
                {
                    string none = setup.UI.Engine.TranslateResourceString(GameText.NoneText);
                    _ = setup.PreferredRaceList.Items.Add(none);
                }

                _ = setup.PingList.Items.AddObject("", item: IntToObject(player.RemoteId));
            }

            int count = setup.PlayerList.Items.Count;
            setup.PlayerListScrollBar.Max = count - 1;
            setup.SelectPlayer(setup.PlayerList.Selected);
            setup.CustomizeLeadersCheckBox.Checked = setup.SetupControl.Settings.CustomizeLeaders;
            int indexOfObject = setup.PlayModeComboBox.Items.IndexOfObject(IntToObject((int)setup.SetupControl.Settings.PlayMode));
            setup.PlayModeComboBox.Selected = indexOfObject;
            setup.ExplorationCheckBox.Checked = setup.SetupControl.Settings.ExplorationEnabled;
            setup.TurnTimeSlider.Position = setup.SetupControl.Settings.TurnTime;
            setup.TurnsSlider.Position = setup.SetupControl.Settings.DayLimit != 0 ? setup.SetupControl.Settings.DayLimit / TurnsPerLimitStep : 0;

            setup.UpdateTurnLimit();
            setup.UpdateTurnTime();
            bool condition = setup.SetupControl.IsHost && setup.SetupControl.IsPlayerSetupValid();
            setup.StartButton.Visible = condition;
            bool host = setup.SetupControl.IsHost;
            setup.PickScenarioButton.Visible = host;
            bool fSetupControlHost = setup.SetupControl.IsHost;
            setup.SettingsFogPanel.Visible = !fSetupControlHost;
            setup.RestartSettingsFogPanel.Visible = !setup.SettingsFogPanel.Visible && setup.SetupControl.Settings.MapDay != 0;
            setup.LeadersOnMapCheckBox.Checked = setup.SetupControl.Settings.LeadersOnMap;
            setup.AlliedVictoryCheckBox.Checked = setup.SetupControl.Settings.AlliedVictory;
            int itemsIndexOfObject = setup.TacticalCombatComboBox.Items.IndexOfObject(IntToObject((int)setup.SetupControl.Settings.TacticalBattleAvailability));
            setup.TacticalCombatComboBox.Selected = itemsIndexOfObject;
            setup.AlwaysViewTacticalCombatCheckBox.Visible = setup.TacticalCombatComboBox.Visible && setup.SetupControl.Settings.TacticalBattleAvailability != TacticalCombatAvailability.Never;
            setup.AlwaysViewTacticalCombatCheckBox.Checked = setup.SetupControl.Settings.AlwaysViewTacticalBattle;
            setup.AlwaysViewTacticalCombatLabel.Visible = setup.AlwaysViewTacticalCombatCheckBox.Visible;
            bool remote = setup.SetupControl.IsRemote;
            setup.PreferredRaceLabel.Visible = remote;
            bool fSetupControlRemote = setup.SetupControl.IsRemote;
            setup.PreferredRaceComboBox.Visible = fSetupControlRemote;
            if (setup.PreferredRaceComboBox.Visible)
            {
                setup.PreferredRaceComboBox.Items.Clear();
                string none = setup.UI.Engine.TranslateResourceString(GameText.NoneText);
                _ = setup.PreferredRaceComboBox.Items.AddObject(none, item: IntToObject(-1));
                for (int i = 0, last = setup.SetupControl.Settings.Count - 1; i <= last; i++)
                {
                    if (!setup.SetupControl.Settings[i].Status.Contains(PlayerSetupStatuses.Fixed))
                    {
                        PlayerSetupSettings? settingRace = setup.SetupControl.Settings[i];
                        string raceNamesPlural = setup.UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[settingRace.Race]);
                        PlayerSetupSettings? setting = setup.SetupControl.Settings[i];
                        _ = setup.PreferredRaceComboBox.Items.AddObject(raceNamesPlural, item: IntToObject(setting.Race));
                    }
                }

                ComboBox comboBox = setup.PreferredRaceComboBox;
                comboBox.NumberVisible = 5;
                comboBox.Sized = false;
                int? preferredRace = setup.SetupControl.RemotePlayer.PreferredRace;
                comboBox.Selected = preferredRace is { } race
                    ? comboBox.Items.IndexOfObject(IntToObject((sbyte)race))
                    : 0;
            }

            int indexOfRace = control.Settings.IndexOfRace(0);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(indexOfRace), playerBox: setup.Side1PlayerComboBox, behaviorBox: setup.Side1BehaviorComboBox, icon: setup.Side1PlayerIcon, playerName: setup.Side1PlayerLabel, info: setup.Side1InfoLabel, fog: setup.Side1FogPanel);
            int fSettingsIndexOfRace = control.Settings.IndexOfRace(1);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(fSettingsIndexOfRace), playerBox: setup.Side2PlayerComboBox, behaviorBox: setup.Side2BehaviorComboBox, icon: setup.Side2PlayerIcon, playerName: setup.Side2PlayerLabel, info: setup.Side2InfoLabel, fog: setup.Side2FogPanel);
            int settingsIndexForSide3 = control.Settings.IndexOfRace(2);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide3), playerBox: setup.Side3PlayerComboBox, behaviorBox: setup.Side3BehaviorComboBox, icon: setup.Side3PlayerIcon, playerName: setup.Side3PlayerLabel, info: setup.Side3InfoLabel, fog: setup.Side3FogPanel);
            int settingsIndexForSide4 = control.Settings.IndexOfRace(3);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide4), playerBox: setup.Side4PlayerComboBox, behaviorBox: setup.Side4BehaviorComboBox, icon: setup.Side4PlayerIcon, playerName: setup.Side4PlayerLabel, info: setup.Side4InfoLabel, fog: setup.Side4FogPanel);
            int settingsIndexForSide5 = control.Settings.IndexOfRace(4);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide5), playerBox: setup.Side5PlayerComboBox, behaviorBox: setup.Side5BehaviorComboBox, icon: setup.Side5PlayerIcon, playerName: setup.Side5PlayerLabel, info: setup.Side5InfoLabel, fog: setup.Side5FogPanel);
            int settingsIndexForSide6 = control.Settings.IndexOfRace(5);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide6), playerBox: setup.Side6PlayerComboBox, behaviorBox: setup.Side6BehaviorComboBox, icon: setup.Side6PlayerIcon, playerName: setup.Side6PlayerLabel, info: setup.Side6InfoLabel, fog: setup.Side6FogPanel);
            int settingsIndexForSide7 = control.Settings.IndexOfRace(6);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide7), playerBox: setup.Side7PlayerComboBox, behaviorBox: setup.Side7BehaviorComboBox, icon: setup.Side7PlayerIcon, playerName: setup.Side7PlayerLabel, info: setup.Side7InfoLabel, fog: setup.Side7FogPanel);
            int settingsIndexForSide8 = control.Settings.IndexOfRace(7);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide8), playerBox: setup.Side8PlayerComboBox, behaviorBox: setup.Side8BehaviorComboBox, icon: setup.Side8PlayerIcon, playerName: setup.Side8PlayerLabel, info: setup.Side8InfoLabel, fog: setup.Side8FogPanel);
            int settingsIndexForSide9 = control.Settings.IndexOfRace(8);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide9), playerBox: setup.Side9PlayerComboBox, behaviorBox: setup.Side9BehaviorComboBox, icon: setup.Side9PlayerIcon, playerName: setup.Side9PlayerLabel, info: setup.Side9InfoLabel, fog: setup.Side9FogPanel);
            int settingsIndexForSide10 = control.Settings.IndexOfRace(9);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide10), playerBox: setup.Side10PlayerComboBox, behaviorBox: setup.Side10BehaviorComboBox, icon: setup.Side10PlayerIcon, playerName: setup.Side10PlayerLabel, info: setup.Side10InfoLabel, fog: setup.Side10FogPanel);
            int settingsIndexForSide11 = control.Settings.IndexOfRace(10);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide11), playerBox: setup.Side11PlayerComboBox, behaviorBox: setup.Side11BehaviorComboBox, icon: setup.Side11PlayerIcon, playerName: setup.Side11PlayerLabel, info: setup.Side11InfoLabel, fog: setup.Side11FogPanel);
            int settingsIndexForSide12 = control.Settings.IndexOfRace(11);
            UpdateScenarioRow(setup, settings: control.Settings.ItemOrNull(settingsIndexForSide12), playerBox: setup.Side12PlayerComboBox, behaviorBox: setup.Side12BehaviorComboBox, icon: setup.Side12PlayerIcon, playerName: setup.Side12PlayerLabel, info: setup.Side12InfoLabel, fog: setup.Side12FogPanel);
            if (setup.SetupControl.IsRemote)
            {
                string connection = setup.UI.SetupEvents.DirectPlay.ConnectionType switch
                {
                    ConnectionType.TCP => setup.UI.Engine.TranslateResourceString(GameText.TcpIpLabel),
                    ConnectionType.IPX => setup.UI.Engine.TranslateResourceString(GameText.IpxText),
                    ConnectionType.Modem => setup.UI.Engine.TranslateResourceString(GameText.ModemText),
                    ConnectionType.Serial => setup.UI.Engine.TranslateResourceString(GameText.SerialText),
                    ConnectionType.None or ConnectionType.Unknown or _ => "",
                };
                SetupSettings setupSettings = setup.SetupControl.Settings;
                int hostIndex = setupSettings.RemotePlayers.IndexOfRemoteId(setupSettings.HostRemoteId);

                string hostName = hostIndex != -1 ? setup.SetupControl.Settings.RemotePlayers[hostIndex].Name : "?";

                setup.HostNameLabel.Visible = true;
                setup.FileNameLabel.Visible = true;
                setup.PlayerNameLabel.Visible = true;
                string format = AbilityRules.Format(setup.UI.Engine.TranslateResourceString(GameText.HostFormat), arguments: [connection, hostName]);
                setup.HostNameLabel.Text = format;
                string formattedText = AbilityRules.Format(setup.UI.Engine.TranslateResourceString(GameText.PlayerNameFormat), arguments: [setup.SetupControl.RemotePlayer.Name]);
                setup.PlayerNameLabel.Text = formattedText;
                string fileNameText = AbilityRules.Format(setup.UI.Engine.TranslateResourceString(GameText.FileNameFormat), arguments: [setup.SetupControl.Settings.MapName]);
                setup.FileNameLabel.Text = fileNameText;
                setup.FileNameLabel.TextColor = setup.SetupControl.RemotePlayer.MapValidation == MapValidationInfo.Invalid ? Color.Red : new Color(157, 157, 157);
            }
            else
            {
                setup.HostNameLabel.Visible = false;
                setup.FileNameLabel.Visible = false;
                setup.PlayerNameLabel.Visible = false;
            }

            string scenarioText = AbilityRules.Format(setup.UI.Engine.TranslateResourceString(GameText.ScenarioFormat), arguments: [setup.SetupControl.Settings.FileName]);
            setup.ScenarioLabel.Text = scenarioText;
            setup.UI.TitleWindow.MainWindow.IsDrawn = false;
        }
    }

    internal static void UpdateScenarioRow(ScenarioSetup setup, PlayerSetupSettings? settings, ComboBox playerBox, ComboBox behaviorBox, Image icon, Label playerName, Label info, Panel fog)
    {
        if (settings is not null)
        {
            bool visible = setup.SetupControl.IsHost && !settings.Status.Contains(PlayerSetupStatuses.Fixed);
            if (visible != playerBox.Visible)
            {
                playerBox.Visible = visible;
            }

            if (playerBox.Visible)
            {
                playerBox.Items.BeginUpdate();
                try
                {
                    playerBox.Items.Clear();
                    setup.SetupControl.ListAvailablePlayers(playerBox.Items);
                }
                finally
                {
                    playerBox.Items.EndUpdate();
                }

                int comboIndex = playerBox.Items.FindLastIndex(
                    (control: setup.SetupControl, behavior: settings.Behavior),
                    match: static (sought, item) =>
                        sought.control.PlayerNameToPlayerId(item) is { } behavior
                        && sought.behavior.PlayerType == behavior.PlayerType
                        && sought.behavior.Flags == behavior.Flags);
                playerBox.Selected = comboIndex;

                playerName.Visible = false;
            }
            else
            {
                playerName.Visible = true;
                if (settings.Behavior.PlayerType == PlayerType.Human && settings.Behavior.Flags != 0)
                {
                    int namePlayerIndex = setup.SetupControl.Settings.RemotePlayers.IndexOfRemoteId(settings.Behavior.Flags);
                    playerName.Text = namePlayerIndex != -1
                        ? setup.SetupControl.Settings.RemotePlayers[namePlayerIndex].Name
                        : setup.UI.Engine.TranslateResourceString(GameTables.HumanText);
                }
                else
                {
                    playerName.Text = setup.UI.Engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)settings.Behavior.PlayerType]);
                }
            }

            info.Text = "";
            info.Visible = setup.SetupControl.IsRemote || settings.Status.Contains(PlayerSetupStatuses.Fixed);
            if (info.Visible)
            {
                if (settings.Status.Contains(PlayerSetupStatuses.Fixed))
                {
                    info.Text = setup.UI.Engine.TranslateResourceString(GameText.FixedText);
                }
                else
                {
                    if (setup.SetupControl.IsRemote && settings.Status.Contains(PlayerSetupStatuses.Forced) && settings.Behavior.PlayerType == PlayerType.Human)
                    {
                        int takenPlayerIndex = setup.SetupControl.Settings.RemotePlayers.IndexOfRemoteId(settings.Behavior.Flags);
                        if (takenPlayerIndex != -1)
                        {
                            // Any race is null and is not this row's race.
                            info.Text = setup.SetupControl.Settings.RemotePlayers[takenPlayerIndex].PreferredRace == settings.Race
                                ? setup.UI.Engine.TranslateResourceString(GameText.TakenText)
                                : setup.UI.Engine.TranslateResourceString(GameText.ForcedText);
                        }
                    }
                    else
                    {
                        if (settings.Behavior.Flags != 0)
                        {
                            info.Text = setup.UI.Engine.TranslateResourceString(GameText.TakenText);
                        }
                        else
                        {
                            if (settings.Behavior.PlayerType is (>= PlayerType.Cpu1 and <= PlayerType.Cpu3) or PlayerType.Cpu4 or PlayerType.Cpu5)
                            {
                                info.Text = setup.UI.Engine.TranslateResourceString(GameTables.PlayerBehaviorTexts[(int)(PlayerBehavior)settings.BehaviorMode]);
                            }
                        }
                    }
                }
            }

            behaviorBox.Visible = setup.SetupControl.IsHost && settings.Behavior.PlayerType is (>= PlayerType.Cpu1 and <= PlayerType.Cpu3) or PlayerType.Cpu4 or PlayerType.Cpu5;
            if (behaviorBox.Visible)
            {
                behaviorBox.Items.BeginUpdate();
                try
                {
                    behaviorBox.Items.Clear();
                    for (PlayerBehavior behavior = PlayerBehavior.Normal; behavior <= PlayerBehavior.Random; behavior++)
                    {
                        string playerBehavior = setup.UI.Engine.TranslateResourceString(GameTables.PlayerBehaviorTexts[(int)behavior]);
                        _ = behaviorBox.Items.AddObject(playerBehavior, item: IntToObject((int)behavior));
                    }
                }
                finally
                {
                    behaviorBox.Items.EndUpdate();
                }
                behaviorBox.Selected = settings.BehaviorMode;
            }

            icon.Visible = settings.Behavior.PlayerType is (>= PlayerType.Human and <= PlayerType.Cpu3) or PlayerType.Cpu4 or PlayerType.Cpu5;
            if (icon.Visible)
            {
                icon.CurrentImage = settings.Behavior.PlayerType switch
                {
                    PlayerType.Cpu1 => 1,
                    PlayerType.Cpu2 => 2,
                    PlayerType.Cpu3 => 3,
                    PlayerType.Cpu4 => 4,
                    PlayerType.Cpu5 => 5,
                    PlayerType.Human or PlayerType.Independent or PlayerType.Free or _ => 0,
                };
            }

            fog.Visible = settings.Status.Contains(PlayerSetupStatuses.Fixed);
        }
        else
        {
            icon.Visible = false;
            playerBox.Visible = false;
            behaviorBox.Visible = false;
            playerName.Visible = false;
            info.Visible = true;
            info.Text = setup.UI.Engine.TranslateResourceString(GameText.UnavailableText);
            fog.Visible = true;
        }
    }
}

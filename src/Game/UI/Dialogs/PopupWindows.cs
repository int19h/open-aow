// Translated from AoWPWindows.pas.
using System.Collections.Immutable;
using System.Globalization;
using Aow.Game.Events;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// published menu components
public sealed partial class PopupWindows(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Menu OverviewsMenu { get; private set; } = null!;

    // AoWPWindows.pas:61
    public void SettingsMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                UI.VideoDialog.ShowModes();
                break;
            case 1:
                ShowSoundSettings(UI.SoundDialog);
                break;
            case 2:
                UI.GamePlayDialog.Window.Visible = true;
                break;
            case 3:
                UI.General.ForgetSidePanelPlaces();
                UI.General.ResetLayout();
                break;
            case 4:
                EmailSettingsDialog.ShowEmailSettings(UI.EmailSettingsDialog);
                break;
            case 5:
                UI.DebugWindow.Show();
                break;
            default:
                break;
        }
    }

    // AoWPWindows.pas:83
    public void DiskMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                UI.FileDialogWindow.Mode = FileDialogMode.Load;
                UI.FileDialogWindow.Window.Visible = true;
                break;
            case 1:
                UI.FileDialogWindow.Mode = FileDialogMode.Save;
                UI.FileDialogWindow.Window.Visible = true;
                break;
            default:
                break;
        }
    }

    // AoWPWindows.pas:91
    public void OverViewsMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                // { Original opens the information book. }
                ShowInformationBook(UI.WorldMap, eventValue: null, done: null);
                break;
            case 1:
                if (UI.Engine.Campaign is not null)
                {
                    UI.WorldMap.ShowCampaignHistory();
                }

                break;
            default:
                break;
        }
    }

    // AoWPWindows.pas:99
    public void TCEndMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                string quitCombat = UI.Engine.TranslateResourceString(QuitCombatText);
                string confirm = UI.Engine.TranslateResourceString(LobbyText.ConfirmText);
                UI.ConfirmationDialog.Confirm(confirm, text: quitCombat, onConfirmed: SurrenderCombat);
                break;
            default:
                break;
        }
    }

    // AOWDialogWin.pas:73, action 6: the seated player gives up the battle.
    internal void SurrenderCombat() => UI.Engine.CombatMapOrNull?.Surrender();

    // AOWDialogWin.pas:73, action 4: the seated player gives up the game.
    private void SurrenderEmpire()
    {
        if (!SeatedCommand.Available(UI))
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        _ = strategicMap.Players[strategicMap.SeatedPlayer].Surrender();
    }

    // The page of the project. The original opens http://www.ageofwonders.com (AoWPWindows.pas:115,
    // deviations.md section 346).
    public const string ProjectWebsiteUrl = "https://github.com/int19h/open-aow";

    // AoWPWindows.pas:107
    public void HelpMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                UI.HelpWindow.ShowHelp(507);
                break;
            case 1:
                UI.HelpWindow.ShowHelp(500);
                break;
            case 2:
                // The original switches to windowed mode first. The port runs borderless
                // fullscreen, and the browser opens over it.
                (RtlHost.Shell ?? throw new InvalidOperationException($"No shell service opens {ProjectWebsiteUrl}")).OpenUrl(ProjectWebsiteUrl);
                break;
            default:
                break;
        }
    }

    // AoWPWindows.pas:73. Keep all three branches across the host boundary.
    public void EndMenuSelect(Menu sender)
    {
        switch (sender.SelectedItem)
        {
            case 0:
                if (SeatedCommand.Available(UI))
                {
                    UI.ConfirmationDialog.Confirm(
                        UI.Engine.TranslateResourceString(LobbyText.ConfirmText),
                        text: UI.Engine.TranslateResourceString(s_surrenderYourEmpireText),
                        onConfirmed: SurrenderEmpire);
                }

                break;
            case 1:
                UI.Engine.StrategicMap.ExitGame(ExitGameMode.Terminate, done: null);
                break;
            case 2:
                if (UI.Engine.Demo)
                {
                    UI.TitleWindow.ShowExitSplash();
                }
                else
                {
                    _ = GameHost.MainForm.CloseRequested();
                }

                break;
            default:
                break;
        }
    }

    // The original fills this table from resource strings in its package initialization (AoWEPACK.dpl InitResStrings table, slots 558E8240 to 558E824C).
    private static readonly ImmutableArray<string> s_victoryConditionTexts = [GameText.NoneText, "Conquer locations", "Accumulate gold", "Accumulate mana"];
    // The original fills this table from resource strings in its package initialization (AoWEPACK.dpl InitResStrings table, slots 558E821C to 558E8224).
    private static readonly ImmutableArray<string> s_playerConnectionTypeTexts = ["Single Computer", "Internet/Lan", "Play by email"];
    private static readonly string s_alliedVictoryFormat = "Allied victory: %s";
    private static readonly string s_conquerMapText = "Conquer the map";
    private static readonly string s_disabledText = "Disabled";
    private static readonly string s_enabledText = "Enabled";
    private static readonly string s_gameTypeFormat = "Game type: %s";
    private static readonly string s_hotSeatText = "Hot Seat";
    private static readonly string s_maximumPlayerHeroesFormat = "Maximum player heroes: %s";
    private static readonly string s_maximumSphereLevelFormat = "Maximum sphere level: %s";
    private static readonly string s_objectiveFormat = "Objective: %s";
    private static readonly string s_playersOnMapFormat = "Players on map: %s";
    private static readonly string s_surrenderYourEmpireText = "Surrender your empire?";
    private static readonly string s_turnModeFormat = "Turn mode: %s";

    internal static string QuitCombatText { get; } = "Surrender your forces?";

    private static readonly string s_mapSettingsText = "Scenario Info:";
    private static readonly string s_dayLimitFormat = "Turn Limit: %s";

    private static void ShowSoundSettings(SoundDialog dialog)
    {
        dialog.AddButton.Visible = false;
        dialog.FindFiles();
        dialog.SoundSetup();
        dialog.Window.Visible = true;
    }

    internal static void ShowInformationBook(WorldMap dialog, ShowBookEventLog? eventValue, ExecuteDoneEvent? done)
    {
        dialog.CloseBookForNextLog();
        dialog.SetBookClosedHandler(DelegateRoutines.RebindDelegate<NotifyEvent<object>>(done));
        dialog.BookContext = eventValue;
        dialog.LeftPageLabel.Text = dialog.UI.Engine.StrategicMap.MapName;
        dialog.LeftPageMemo.Items.Clear();
        dialog.LeftPageMemo.Items.AddStrings((DelphiStringCollection)(object)dialog.UI.Engine.StrategicMap.Description);
        string text = dialog.UI.Engine.TranslateResourceString(s_mapSettingsText);
        dialog.RightPageLabel.Text = text;
        dialog.RightPageMemo.Items.Clear();
        if (dialog.UI.Engine.StrategicMap.VictoryCondition == StrategicMapVictoryCondition.None)
        {
            string conquerMapText = dialog.UI.Engine.TranslateResourceString(s_conquerMapText);
            string objectiveFormat = dialog.UI.Engine.TranslateResourceString(s_objectiveFormat);
            FormatArg objectiveArgument = (FormatArg)conquerMapText;
            string objectiveLine = AbilityRules.Format(objectiveFormat, arguments: new ReadOnlySpan<FormatArg>(ref objectiveArgument));
            _ = dialog.RightPageMemo.Items.Add(objectiveLine);
        }
        else
        {
            string victoryConditionText = dialog.UI.Engine.TranslateResourceString(s_victoryConditionTexts[(int)dialog.UI.Engine.StrategicMap.VictoryCondition]);
            string objectiveFormat = dialog.UI.Engine.TranslateResourceString(s_objectiveFormat);
            FormatArg objectiveArgument = (FormatArg)victoryConditionText;
            string objectiveLine = AbilityRules.Format(objectiveFormat, arguments: new ReadOnlySpan<FormatArg>(ref objectiveArgument));
            _ = dialog.RightPageMemo.Items.Add(objectiveLine);
        }
        if (dialog.UI.Engine.StrategicMap.DayLimit > 0)
        {
            string dayLimitFormat = dialog.UI.Engine.TranslateResourceString(s_dayLimitFormat);
            FormatArg dayLimitArgument = (FormatArg)dialog.UI.Engine.StrategicMap.DayLimit.ToString(CultureInfo.InvariantCulture);
            string dayLimitLine = AbilityRules.Format(dayLimitFormat, arguments: new ReadOnlySpan<FormatArg>(ref dayLimitArgument));
            _ = dialog.RightPageMemo.Items.Add(dayLimitLine);
        }
        if (dialog.UI.Engine.StrategicMap.AlliedVictory)
        {
            string enabledText = dialog.UI.Engine.TranslateResourceString(s_enabledText);
            string alliedVictoryFormat = dialog.UI.Engine.TranslateResourceString(s_alliedVictoryFormat);
            FormatArg enabledArgument = (FormatArg)enabledText;
            string alliedLine = AbilityRules.Format(alliedVictoryFormat, arguments: new ReadOnlySpan<FormatArg>(ref enabledArgument));
            _ = dialog.RightPageMemo.Items.Add(alliedLine);
        }
        else
        {
            string disabledText = dialog.UI.Engine.TranslateResourceString(s_disabledText);
            string alliedVictoryFormat = dialog.UI.Engine.TranslateResourceString(s_alliedVictoryFormat);
            FormatArg disabledArgument = (FormatArg)disabledText;
            string alliedLine = AbilityRules.Format(alliedVictoryFormat, arguments: new ReadOnlySpan<FormatArg>(ref disabledArgument));
            _ = dialog.RightPageMemo.Items.Add(alliedLine);
        }
        int count = dialog.UI.Engine.StrategicMap.Players.Count;
        string playersOnMapFormat = dialog.UI.Engine.TranslateResourceString(s_playersOnMapFormat);
        FormatArg playerCountArgument = (FormatArg)(count - 1).ToString(CultureInfo.InvariantCulture);
        string playersOnMapLine = AbilityRules.Format(playersOnMapFormat, arguments: new ReadOnlySpan<FormatArg>(ref playerCountArgument));
        _ = dialog.RightPageMemo.Items.Add(playersOnMapLine);
        string maximumSphereFormat = dialog.UI.Engine.TranslateResourceString(s_maximumSphereLevelFormat);
        FormatArg sphereCountArgument = (FormatArg)dialog.UI.Engine.StrategicMap.SphereCount.ToString(CultureInfo.InvariantCulture);
        string sphereLevelLine = AbilityRules.Format(maximumSphereFormat, arguments: new ReadOnlySpan<FormatArg>(ref sphereCountArgument));
        _ = dialog.RightPageMemo.Items.Add(sphereLevelLine);
        string maximumHeroesFormat = dialog.UI.Engine.TranslateResourceString(s_maximumPlayerHeroesFormat);
        FormatArg heroCountArgument = (FormatArg)dialog.UI.Engine.StrategicMap.HeroCountMax.ToString(CultureInfo.InvariantCulture);
        string heroesLine = AbilityRules.Format(maximumHeroesFormat, arguments: new ReadOnlySpan<FormatArg>(ref heroCountArgument));
        _ = dialog.RightPageMemo.Items.Add(heroesLine);
        StrategicMap strategicMap = dialog.UI.Engine.StrategicMap;
        if (strategicMap.ConnectionType == PlayerConnectionType.Local && strategicMap.RequestCombatType)
        {
            string connectionTypeText = dialog.UI.Engine.TranslateResourceString(s_playerConnectionTypeTexts[(int)strategicMap.ConnectionType]);
            string hotSeatText = dialog.UI.Engine.TranslateResourceString(s_hotSeatText);
            string gameTypeFormat = dialog.UI.Engine.TranslateResourceString(s_gameTypeFormat);
            FormatArg gameTypeArgument = (FormatArg)(connectionTypeText + "/" + hotSeatText);
            string gameTypeLine = AbilityRules.Format(gameTypeFormat, arguments: new ReadOnlySpan<FormatArg>(ref gameTypeArgument));
            _ = dialog.RightPageMemo.Items.Add(gameTypeLine);
        }
        else
        {
            string connectionTypeText = dialog.UI.Engine.TranslateResourceString(s_playerConnectionTypeTexts[(int)dialog.UI.Engine.StrategicMap.ConnectionType]);
            string gameTypeFormat = dialog.UI.Engine.TranslateResourceString(s_gameTypeFormat);
            FormatArg gameTypeArgument = (FormatArg)connectionTypeText;
            string gameTypeLine = AbilityRules.Format(gameTypeFormat, arguments: new ReadOnlySpan<FormatArg>(ref gameTypeArgument));
            _ = dialog.RightPageMemo.Items.Add(gameTypeLine);
        }
        string playModeText = dialog.UI.Engine.TranslateResourceString(GameText.PlayModeTexts[(int)dialog.UI.Engine.StrategicMap.PlayMode]);
        string turnModeFormat = dialog.UI.Engine.TranslateResourceString(s_turnModeFormat);
        FormatArg playModeArgument = (FormatArg)playModeText;
        string turnModeLine = AbilityRules.Format(turnModeFormat, arguments: new ReadOnlySpan<FormatArg>(ref playModeArgument));
        _ = dialog.RightPageMemo.Items.Add(turnModeLine);
        dialog.LeftPagePicture.Visible = false;
        dialog.RightPagePicture.Visible = false;
        dialog.LeftPageMemo.Visible = true;
        dialog.RightPageMemo.Visible = true;
        dialog.BackButton.Visible = false;
        dialog.CancelButton.Visible = false;
        dialog.NextButton.Visible = false;
        dialog.Book.Visible = true;
        _ = (dialog.Book.BackSurface?.Clear(dialog.Book.MaskColor));
        dialog.UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
    }
}

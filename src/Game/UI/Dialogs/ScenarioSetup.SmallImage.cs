using System.Collections.Immutable;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Graphics;

namespace Aow.Game.UI.Dialogs;

// On an image lower than 480 rows the page has the height of the image. The pane with the network players and the chat
// is hidden, and the pane with the options ends above the lower edge with its three buttons. That pane has no room for
// the options that only a network game has, so they stand in one row below the sides (issue 778).
public sealed partial class ScenarioSetup
{
    // The cover of the options that a running game keeps starts at the frame of the miscellaneous options.
    private const int RestartCoverTop = 130;
    private const int SettingsCoverMargin = 10;

    // The label of an option of a network game is this far below the last side, and its field is below the label.
    private const int NetworkLabelGap = 5;
    private const int NetworkFieldRow = 13;
    private const int CheckBoxTextColumn = 15;

    // The colors of the network options on a full image, in their order.
    private ImmutableArray<Color> _fullOptionColors = [];

    private Control[] NetworkOptions => [TacticalCombatLabel, TacticalCombatComboBox, AlwaysViewTacticalCombatCheckBox, AlwaysViewTacticalCombatLabel, PreferredRaceLabel, PreferredRaceComboBox];

    private bool IsSmallImage => UI.General.Manager.IsSmallImage;

    private void PrepareSmallLayout()
    {
        _fullOptionColors = [.. NetworkOptions.Select(static option => option.TextColor)];
        ScenarioSetupPanel.SmallLayout = ArrangeSmall;
        ScenarioSetupPanel.LayoutSwitched += (_, _) => MoveNetworkOptions();
    }

    private void ArrangeSmall()
    {
        ScenarioSetupPanel.TakeImageHeight();
        int pageHeight = UI.General.Manager.WinHeight;
        UIComponent sides = NamedControl("SidesPnl");
        sides.WinHeight = pageHeight - sides.WinTop;
        NamedControl("ChatPnl").Visible = false;
        Alignment settings = NamedControl("SettingsPnl").Alignment;
        int settingsHeight = pageHeight - settings.TopOffset - settings.BottomOffset;
        SettingsFogPanel.WinHeight = settingsHeight - SettingsCoverMargin;
        RestartSettingsFogPanel.WinHeight = settingsHeight - RestartCoverTop;
        ArrangeNetworkOptions();
    }

    // Each of the three options is below a column of the sides.
    private void ArrangeNetworkOptions()
    {
        UIComponent first = NamedControl("R4Pnl");
        int second = NamedControl("R8Pnl").WinLeft;
        int third = NamedControl("R12Pnl").WinLeft;
        int labelTop = first.WinTop + first.WinHeight + NetworkLabelGap;
        int fieldTop = labelTop + NetworkFieldRow;
        Place(TacticalCombatLabel, left: first.WinLeft, top: labelTop);
        Place(TacticalCombatComboBox, left: first.WinLeft, top: fieldTop);
        TacticalCombatComboBox.WinWidth = first.WinWidth;
        Place(AlwaysViewTacticalCombatCheckBox, left: second, top: fieldTop);
        Place(AlwaysViewTacticalCombatLabel, left: second + CheckBoxTextColumn, top: fieldTop + 2);
        Place(PreferredRaceLabel, left: third, top: labelTop);
        Place(PreferredRaceComboBox, left: third, top: fieldTop);
        PreferredRaceComboBox.WinWidth = first.WinWidth;

        static void Place(UIComponent control, int left, int top)
        {
            control.Alignment.AlignWidth = AlignWidth.Left;
            control.Alignment.AlignHeight = AlignHeight.Top;
            control.Alignment.LeftOffset = left;
            control.Alignment.TopOffset = top;
        }
    }

    // The scroll bar of a list follows its list into the other pane.
    private void MoveNetworkOptions()
    {
        BaseWindow pane = (BaseWindow)NamedControl(IsSmallImage ? "SidesPnl" : "SettingsPnl");
        foreach (Control option in NetworkOptions.Where(option => option.OwnerComponent != pane))
        {
            option.Window = pane;
        }

        LockNetworkOptions();
        ScenarioSetupPanel.Setup();
    }

    // The cover of the options, which keeps a player who is not the host from changing them, does not reach the row
    // below the sides. The row has the bright picture of the page behind it, so its labels are white.
    private void LockNetworkOptions()
    {
        bool isSmall = IsSmallImage;
        bool canChange = !isSmall || SetupControlOrNull is null or { IsHost: true };
        Control[] options = NetworkOptions;
        for (int i = 0; i < options.Length; i++)
        {
            Control option = options[i];
            bool isPreferredRace = option == PreferredRaceLabel || option == PreferredRaceComboBox;
            option.CaptureInput = canChange || isPreferredRace;
            option.TextColor = !option.CaptureInput ? Color.Gray : isSmall && option is Label ? Color.White : _fullOptionColors[i];
        }
    }
}

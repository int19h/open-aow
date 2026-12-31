using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// On an image lower than 480 rows the page has the height of the image. The pane with the network players and the chat
// is hidden, and the pane with the options ends above the lower edge with its three buttons (issue 778).
public sealed partial class ScenarioSetup
{
    // The cover of the options that a running game keeps starts at the frame of the miscellaneous options.
    private const int RestartCoverTop = 130;
    private const int SettingsCoverMargin = 10;

    // The label of the preferred side stands this far above the lower edge, over its field.
    private const int PreferredRaceLabelBottom = 135;

    private void ArrangeSmall()
    {
        ScenarioSetupPanel.TakeImageHeight();
        int pageHeight = UI.General.Manager.WinHeight;
        UIComponent sides = NamedControl("SidesPnl");
        sides.WinHeight = pageHeight - sides.WinTop;
        NamedControl("ChatPnl").Visible = false;
        Alignment settings = NamedControl("SettingsPnl").Alignment;
        int settingsHeight = pageHeight - settings.TopOffset - settings.BottomOffset;
        PreferredRaceLabel.Alignment.TopOffset = settingsHeight - PreferredRaceLabelBottom;
        SettingsFogPanel.WinHeight = settingsHeight - SettingsCoverMargin;
        RestartSettingsFogPanel.WinHeight = settingsHeight - RestartCoverTop;
    }
}

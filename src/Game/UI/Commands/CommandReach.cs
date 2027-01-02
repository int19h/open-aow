using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>
/// Where the commands work: where the player can open the dragon menu or press a button of the title. A command that opens a
/// dialog of the game names it once, and that dialog counts nowhere.
/// </summary>
internal static class CommandReach
{
    /// <param name="open">A dialog that does not count, because the command belongs to it.</param>
    public static bool Everywhere(UIContext ui, WindowControl? open = null) => DragonMenu(ui, open) || Title(ui, open);

    /// <summary>
    /// Where a file opens: everywhere, and on the page that starts a scenario, because the file takes its place. A second file
    /// waits for the answer about the game that the first one ends.
    /// </summary>
    public static bool Files(UIContext ui)
        => ui.Engine.StrategicMapOrNull?.PlayerControl.IsExitWaiting != true && (Everywhere(ui) || ScenarioPage(ui));

    private static bool ScenarioPage(UIContext ui)
        => (ui.MultiWindow.MultiPanel.Visible || ui.ScenarioSetup.ScenarioSetupPanel.Visible) && TakesInput(ui, window: ui.TitleWindow.MainWindow, open: null);

    /// <summary>The task bar of the map or of the battle takes a click now.</summary>
    /// <param name="open">A dialog that does not count, because the command belongs to it.</param>
    public static bool DragonMenu(UIContext ui, WindowControl? open = null)
        => TakesInput(ui, window: ui.TaskBar.TaskWindow, open);

    // The title takes a click now. The set-up of a game and the last picture of the demo lie above it.
    private static bool Title(UIContext ui, WindowControl? open)
        => !ui.TitleWindow.MainWindow.Visible && TakesInput(ui, window: ui.TitleScene.Window, open);

    private static bool TakesInput(UIContext ui, WindowControl window, WindowControl? open)
        => window.Visible
            && window.Priority >= ui.General.Manager.PendingOverlayPriority
            && ui.General.FindTransientWindows().All(modal => modal == open);
}

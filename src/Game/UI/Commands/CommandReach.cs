using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>Where the commands work: where the player can open the dragon menu or press a button of the title.</summary>
internal static class CommandReach
{
    public static bool Everywhere(UIContext ui) => DragonMenu(ui) || Title(ui);

    /// <summary>The task bar of the map or of the battle takes a click now.</summary>
    /// <param name="open">A dialog that does not count, because the command belongs to it.</param>
    public static bool DragonMenu(UIContext ui, WindowControl? open = null)
        => TakesInput(ui, window: ui.TaskBar.TaskWindow, open);

    /// <summary>The title takes a click now. The set-up of a game and the last picture of the demo lie above it.</summary>
    /// <param name="open">A dialog that does not count, because the command belongs to it.</param>
    public static bool Title(UIContext ui, WindowControl? open = null)
        => !ui.TitleWindow.MainWindow.Visible && TakesInput(ui, window: ui.TitleScene.Window, open);

    private static bool TakesInput(UIContext ui, WindowControl window, WindowControl? open)
        => window.Visible
            && window.Priority >= ui.General.Manager.PendingOverlayPriority
            && ui.General.FindTransientWindows().All(modal => modal == open);
}

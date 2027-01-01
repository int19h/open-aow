namespace Aow.Game.UI.Dialogs;

// The window on an image that is lower than the window (issue 788). The lists of files give the rows that are missing.
// The name and the values of the selected file stay whole below them.
public sealed partial class FileDialogWindow
{
    private void ArrangeSmall()
    {
        int missingRows = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight);
        NamedControl("NewLBFr").WinHeight -= missingRows;
        NamedControl("SaveLBFr").WinHeight -= missingRows;
    }
}

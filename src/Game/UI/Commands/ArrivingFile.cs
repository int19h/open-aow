using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>
/// A save or a map that the player opens outside of the game: at the start, with a drop on the window, in the file manager
/// or in the dialog of the system. It waits here until the game can open it (docs/specs/platform.md section 3.2).
/// </summary>
internal sealed class ArrivingFile(UIContext ui)
{
    private volatile string? _path;

    public bool IsWaiting => _path is not null;

    /// <summary>Opens this file of the host as soon as the game can. The last one wins. Any thread can call it.</summary>
    public void Open(string path) => _path = path;

    /// <summary>
    /// Opens the file that waits, where the player can open one by hand. It waits behind a dialog, a battle and a page, and it
    /// ends the intro as a click does. The host calls it between two updates of the game.
    /// </summary>
    public void OpenWhenPossible()
    {
        if (_path is null)
        {
            return;
        }

        if (ui.IntroScene.Window.Visible)
        {
            ui.IntroScene.Finish();
        }

        if (CommandReach.Files(ui) && Interlocked.Exchange(ref _path, value: null) is { } path)
        {
            ui.FileDialogWindow.OpenFromHost(path);
            if (ui.TitleScene.Window.Visible)
            {
                // A start with a file shows the title without its song, because the game comes next. This file did not open.
                ui.TitleScene.PlayMusic();
            }
        }
    }
}

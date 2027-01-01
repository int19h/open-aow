using Aow.Game.Host;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UnitWindow
{
    public void UnitWinEnter() => GameHost.MainForm.FCursorImage = _cursorImage;
    public void UnitWinExit() => GameHost.MainForm.FCursorImage = null;

    // The picture of an item in the hand comes back when the pointer enters the window.
    public void UnitWinShow() => GameHost.MainForm.FCursorImage = null;
}

namespace Aow.Game.UI.Dialogs;

// The window on an image that is lower than the window (issue 788). Its winged frame ends above its lower edge, so the
// empty rows below the frame go off the image.
public sealed partial class NewTurnDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = () => Window.EmptyBottomRows = Window.WinHeight > Window.WindowManager.WinHeight ? UIGraphics.WingedFrameEmptyRows : 0;
    }
}

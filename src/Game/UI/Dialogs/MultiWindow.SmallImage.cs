using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class MultiWindow
{
    // The gap between the upper pane and the pane of the Back button on an image lower than 480 rows.
    private const int SmallPaneGap = 6;

    // The rows of that pane down to the end of its button. On a lower image the pane covers the empty rows of the upper
    // pane, and its own empty rows are below the image.
    private const int BackButtonRows = 48;

    public override void Loaded()
    {
        base.Loaded();
        MultiPanel.SmallLayout = MultiPanel.TakeImageHeight;
        MultiPanel.LayoutSwitched += (_, _) => PlaceBottomPanel();
    }

    // The pane of the Back button lies at the lower edge of the page, and on a small image directly below the upper
    // pane. While the menu opens, it comes up from below.
    private void PlaceBottomPanel()
    {
        int openTop = UI.General.Manager.IsSmallImage
            ? Math.Min(GamePanel.WinHeight + SmallPaneGap, val2: UI.General.Manager.WinHeight - BackButtonRows)
            : WindowManager.FullImageHeight - BottomPanel.WinHeight;
        BottomPanel.WinTop = openTop + GamePanel.WinHeight - _menuHeight;
    }
}

using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class MultiWindow
{
    // The gap between the upper pane and the pane of the Back button on an image lower than 480 rows.
    private const int SmallPaneGap = 6;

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
            ? GamePanel.WinHeight + SmallPaneGap
            : WindowManager.FullImageHeight - BottomPanel.WinHeight;
        BottomPanel.WinTop = openTop + GamePanel.WinHeight - _menuHeight;
    }
}

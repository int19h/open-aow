using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The layout for an image lower than 480 rows (issue 778). The rows that are missing go from the picture of the
// town: the panels below it start higher and keep their height.
public sealed partial class CityScreen
{
    // The picture ends this many rows further down in the town than the full one does, so the wall is in it.
    private const int SmallPictureLowerRows = 66;

    // The heights in the full layout.
    private int FullWindowHeight { get; set; }
    private int FullPictureHeight { get; set; }

    private int MissingRows
        => Window.WindowManagerOrNull is { IsSmallImage: true } manager ? Math.Max(0, val2: FullWindowHeight - manager.WinHeight) : 0;

    // The part of the scroll position that belongs to the layout. The arrow keys change _viewY and not this.
    private int PictureScroll => MissingRows > 0 ? MissingRows + SmallPictureLowerRows : 0;

    // The pillars stand beside the panel of the overview. They have no room when it starts higher.
    private bool HasPillars => _mode == CityPage.Info && MissingRows == 0;

    private void PrepareSmallLayout()
    {
        FullWindowHeight = Window.WinHeight;
        FullPictureHeight = InfoPanel.WinTop - MapView.WinTop;
        Window.SmallLayout = () =>
        {
            InfoPanel.Alignment.TopOffset -= MissingRows;
            ActivityPanel.Alignment.TopOffset -= MissingRows;
        };
        Window.LayoutSwitched += (_, _) =>
        {
            LeftPillar.Visible = HasPillars;
            RightPillar.Visible = HasPillars;
            EndPictureAbove(_mode == CityPage.Info ? InfoPanel : ActivityPanel);
        };
    }

    // The offset is the top of the panel, and unlike WinTop it is right before the panel is laid out again.
    private void EndPictureAbove(Panel panel) => MapView.WinHeight = panel.Alignment.TopOffset - MapView.WinTop;
}

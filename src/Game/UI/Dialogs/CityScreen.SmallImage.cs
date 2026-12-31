using Aow.Game.Combat;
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

    // The part of the scroll position that belongs to the layout. _viewY is the position in the full picture.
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

    // The rows between the town and the edge of its picture that never show.
    private const int PictureEdge = 16;

    private int LastPictureRow(CombatMap preview) => preview.MaxPixelY - MapView.WinHeight - PictureEdge;

    // The row of the town at the top of the picture.
    private int FirstPictureRow(CombatMap preview)
        => Math.Max(PictureEdge, val2: Math.Min(_viewY + PictureScroll, val2: LastPictureRow(preview)));

    // The lower edge of a small picture is the lower edge of the full one, although the small one shows lower rows
    // than its scroll position says. The upper edge follows by itself, because the full picture starts higher.
    private void ScrollPicture(int rows)
    {
        if (MissingRows == 0 || _preview is null)
        {
            _viewY += rows;
            return;
        }

        int row = FirstPictureRow(_preview) + rows;
        int last = LastPictureRow(_preview);
        _viewY = row >= last ? last - MissingRows : Math.Max(PictureEdge, val2: row) - PictureScroll;
    }
}

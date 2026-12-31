namespace Aow.Game.UI.Dialogs;

// The window on a small image (issue 778). It has the height of the image, and the rows that are missing go from the
// map. The list gives one entry when the map has no more than the rows around one place.
public sealed partial class DisjunctionDialog
{
    // The most rows that the map gives before the list gives one entry. On a very low image the map gives more.
    private const int FirstMapCut = 41;
    private const int ListCut = 17;

    private void ArrangeSmall()
    {
        int missingRows = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight);
        int mapCut = Math.Max(Math.Min(missingRows, val2: FirstMapCut), val2: missingRows - ListCut);
        MapView.WinHeight -= mapCut;
        NamedControl("MapViewPnl").WinHeight -= mapCut;
        NamedControl("T4LBPnl").Alignment.TopOffset -= mapCut;
    }
}

namespace Aow.Game.UI.Dialogs;

/// <summary>The sizes of the side panels in the first layout of an image (AoWWinMan.pas:231).</summary>
/// <param name="WorldWidth">The width of the panels of the world map.</param>
/// <param name="WorldHeight">The height of the panels of the world map. Party and Structure start below the first one.</param>
/// <param name="BattleWidth">The width of the panels of a battle.</param>
/// <param name="BattleMapHeight">The height of Battle Map.</param>
/// <param name="BattleUnitHeight">The height of Unit, which takes the other rows.</param>
internal readonly record struct SidePanelSizes(int WorldWidth, int WorldHeight, int BattleWidth, int BattleMapHeight, int BattleUnitHeight)
{
    // The sizes of the two scanner windows on the full image of the original. A larger image keeps their shape.
    private const int ScannerWidth = 200;
    private const int ScannerHeight = 216;
    private const int BattleScannerWidth = 150;
    private const int BattleScannerHeight = 170;

    // The rows of that image without the task bar.
    private const int FullRowsAboveTaskBar = 432;

    // A higher image has room for three panels of the world map.
    private const int LastHeightForTwoPanels = 700;

    /// <summary>
    /// The width is the one that the panels really get. A window enforces its minimum width when it takes its size, which
    /// is after the layout, so a width below the minimum keeps too little space free (deviations.md section 345).
    /// </summary>
    public static SidePanelSizes Of(int imageHeight, int taskBarHeight, int worldMinWidth, int battleMinWidth)
    {
        int rows = imageHeight - taskBarHeight;
        int worldHeight = imageHeight > LastHeightForTwoPanels ? rows / 3 : rows / 2;
        int battleMapHeight = rows * BattleScannerHeight / FullRowsAboveTaskBar;
        return new(
            WorldWidth: Math.Max(worldMinWidth, val2: worldHeight * ScannerWidth / ScannerHeight),
            WorldHeight: worldHeight,
            BattleWidth: Math.Max(battleMinWidth, val2: battleMapHeight * BattleScannerWidth / BattleScannerHeight),
            BattleMapHeight: battleMapHeight,
            BattleUnitHeight: rows - battleMapHeight);
    }
}

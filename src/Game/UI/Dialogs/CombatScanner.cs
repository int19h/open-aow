
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CombatScanner(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window CombatScannerWindow { get; private set; } = null!;
    public Scanner Scanner { get; private set; } = null!;

    internal override void ForgetWorld() => Scanner.SetMap(null);

    // AoWTCScanner.pas:38
    public void ScannerChangeTileBox()
    {
        UI.MapWindow.MapViewer.SceneX = (Scanner.TileBoxLeft + MapLevel.BorderWidth) * Scanner.ScenePixelsPerHex;
        UI.MapWindow.MapViewer.SceneY = (Scanner.TileBoxTop + MapLevel.BorderWidth) * Scanner.ScenePixelsPerHex;
        if (UI.Engine.StrategicMap.SeatedPlayer is not null)
        {
            Scanner.SetTileBoxWidth(UI.MapWindow.MapViewer.SceneWidth / HexGeometry.ColumnPixels);
            Scanner.SetTileBoxHeight(UI.MapWindow.MapViewer.SceneHeight / HexGeometry.RowPixels);
            Scanner.TileBoxLeft = (UI.MapWindow.MapViewer.SceneX / HexGeometry.ColumnPixels) - MapLevel.BorderWidth;
            Scanner.TileBoxTop = (UI.MapWindow.MapViewer.SceneY / HexGeometry.RowPixels) - MapLevel.BorderWidth;
        }
    }

    // AoWTCScanner.pas:51
    public void TCScannerWinDrag()
    {
        CombatScannerWindow.Alignment.RightOffset = CombatScannerWindow.WindowManager.WinWidth - CombatScannerWindow.WinLeft - CombatScannerWindow.WinWidth;
        CombatScannerWindow.Alignment.TopOffset = CombatScannerWindow.WinTop;
    }

    // AoWTCScanner.pas:60
    public void SMinIconClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        CombatScannerWindow.Visible = false;
    }
}

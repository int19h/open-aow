
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;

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
        Scanner.MoveView(UI.MapWindow.MapViewer);
        if (UI.Engine.StrategicMap.SeatedPlayer is not null)
        {
            Scanner.ShowView(UI.MapWindow.MapViewer);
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
        UI.General.NoteClosedByPlayer(CombatScannerWindow, isClosed: true);
    }
}

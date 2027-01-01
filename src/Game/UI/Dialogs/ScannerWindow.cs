using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class ScannerWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; private set; } = null!;
    public TabPanel ScannerTabs { get; private set; } = null!;
    public CheckBox BuildingCheckBox { get; private set; } = null!;
    public CheckBox ArmyCheckBox { get; private set; } = null!;
    public CheckBox NaturalCheckBox { get; private set; } = null!;
    public Scanner Scanner { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;

    internal override void ForgetWorld() => Scanner.SetMap(null);

    // AoWSWindow.pas:51
    public void ScannerTabChange()
    {
        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            switch (ScannerTabs.Selected)
            {
                case 0:
                    Scanner.UpdateStep = -1;
                    strategicMap.ViewLevel(0);
                    break;
                case 1:
                    Scanner.UpdateStep = -1;
                    UI.Engine.StrategicMap.ViewLevel(1);
                    break;
                case 2:
                    Scanner.UpdateStep = -1;
                    UI.Engine.StrategicMap.ViewLevel(2);
                    break;
                default:
                    break;
            }
        }
    }

    // AoWSWindow.pas:61
    public void ArmyCheckChange(CheckBox sender)
    {
        Scanner.AreArmiesShown = ArmyCheckBox.Checked;
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSWindow.pas:67
    public void BuildingCheckChange(CheckBox sender)
    {
        Scanner.AreBuildingsShown = BuildingCheckBox.Checked;
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSWindow.pas:73
    public void NaturalCheckChange(CheckBox sender)
    {
        Scanner.AreNaturalsShown = NaturalCheckBox.Checked;
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSWindow.pas:79
    public void ScannerWindowResize()
    {
        MainWindow.Alignment.RightOffset = MainWindow.WindowManager.WinWidth - MainWindow.WinLeft - MainWindow.WinWidth;
        MainWindow.Alignment.TopOffset = MainWindow.WinTop;
    }

    // AoWSWindow.pas:88
    public void SMinIconClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        MainWindow.Visible = false;
    }

    // AoWSWindow.pas:94
    public void ScannerChangeTileBox()
    {
        UI.MapWindow.MapViewer.SceneX = (UI.ScannerWindow.Scanner.TileBoxLeft + MapLevel.BorderWidth) * Scanner.ScenePixelsPerHex;
        UI.MapWindow.MapViewer.SceneY = (UI.ScannerWindow.Scanner.TileBoxTop + MapLevel.BorderWidth) * Scanner.ScenePixelsPerHex;
        if (UI.Engine.StrategicMap.SeatedPlayer is not null)
        {
            UI.ScannerWindow.Scanner.SetTileBoxWidth(UI.MapWindow.MapViewer.SceneWidth / HexGeometry.ColumnPixels);
            UI.ScannerWindow.Scanner.SetTileBoxHeight(UI.MapWindow.MapViewer.SceneHeight / HexGeometry.RowPixels);
            UI.ScannerWindow.Scanner.TileBoxLeft = (UI.MapWindow.MapViewer.SceneX / HexGeometry.ColumnPixels) - MapLevel.BorderWidth;
            UI.ScannerWindow.Scanner.TileBoxTop = (UI.MapWindow.MapViewer.SceneY / HexGeometry.RowPixels) - MapLevel.BorderWidth;
        }
    }

    // AoWSWindow.pas:107
    public void ScannerTabMouseDown(MouseButton button, ShiftStates shift, int x, int y) => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWSWindow.pas:110
    public void HelpClick() => UI.HelpWindow.ShowHelp(501);
}

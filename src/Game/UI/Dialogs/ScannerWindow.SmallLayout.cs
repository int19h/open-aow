using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The panel in the stack of side panels on a small image (issue 778).
public sealed partial class ScannerWindow
{
    public override void Loaded()
    {
        base.Loaded();
        ScannerField field = new(Scanner, frame: (Frame)NamedControl("ScannerFrame"), BuildingCheckBox, ArmyCheckBox, NaturalCheckBox, ScannerTabs);
        MainWindow.SmallLayout = () =>
        {
            field.Arrange(MainWindow.MinHeight);
            SidePanelStack.ArrangePanel(MainWindow, removed: [NamedControl("SMinIcon")], kept: [NamedControl("Help")]);
        };
    }
}

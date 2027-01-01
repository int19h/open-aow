using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The panel in the stack of side panels on a small image (issue 778).
public sealed partial class CombatScanner
{
    public override void Loaded()
    {
        base.Loaded();
        ScannerField field = new(Scanner, frame: (Frame)NamedControl("ScannerFr"));
        CombatScannerWindow.SmallLayout = () =>
        {
            field.Arrange(CombatScannerWindow.MinHeight);
            SidePanelStack.ArrangePanel(CombatScannerWindow, removed: [NamedControl("SMinIcon")]);
        };
    }
}

using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The title bar in the stack of side panels on a small image (issue 778).
public sealed partial class ControlWindow
{
    public override void Loaded()
    {
        base.Loaded();
        PartyGuardCheckBox.RequiresTap = true;
        MainWindow.SmallLayout = () => SidePanelStack.ArrangePanel(MainWindow, removed: [NamedControl("CWMinIcon"), NamedControl("Close")], kept: [NamedControl("Center"), NamedControl("Help")]);
    }
}

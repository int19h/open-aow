using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The title bar in the stack of side panels on a small image (issue 778).
// The Cancel button of the panel does the same as its close button.
public sealed partial class TargetSelectionDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = () => SidePanelStack.ArrangePanel(Window, removed: [NamedControl("Close")]);
    }
}

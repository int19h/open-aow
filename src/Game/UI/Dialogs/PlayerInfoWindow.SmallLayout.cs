using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The title bar in the stack of side panels on a small image (issue 778).
public sealed partial class PlayerInfoWindow
{
    public override void Loaded()
    {
        base.Loaded();
        MainWindow.SmallLayout = () => SidePanelStack.ArrangeTitleBar([NamedControl("Min")], kept: [NamedControl("Center"), NamedControl("Help")]);
    }
}

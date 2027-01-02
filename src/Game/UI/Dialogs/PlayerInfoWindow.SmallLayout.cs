using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The title bar in the stack of side panels on a small image (issue 778).
public sealed partial class PlayerInfoWindow
{
    public override void Loaded()
    {
        base.Loaded();
        EventList.EndsWithNewest = true;
        MainWindow.SmallLayout = () =>
        {
            SidePanelStack.ArrangePanel(MainWindow, removed: [NamedControl("Min")], kept: [NamedControl("Center"), NamedControl("Help")]);
            // The panel gets another height with each image and each panel beside it (issue 784).
            EventList.KeepsEnd = true;
        };
        MainWindow.LayoutSwitched += (_, _) => EventList.KeepsEnd = UI.General.Manager.IsSmallImage;
    }
}

using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The window on an image that is lower than the window (issue 788). The map gives the rows that are missing, and what
// is below it moves up.
public sealed partial class CombatChoice
{
    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = ArrangeSmall;
    }

    private void ArrangeSmall()
    {
        int missingRows = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight);
        int mapBottom = MapView.WinTop + MapView.WinHeight;
        MapView.WinHeight -= missingRows;
        foreach (UIComponent control in Window.Children.Where(control => control.Alignment.AlignHeight == AlignHeight.None && control.WinTop >= mapBottom))
        {
            control.WinTop -= missingRows;
        }
    }
}

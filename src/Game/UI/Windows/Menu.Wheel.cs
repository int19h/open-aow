using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

public partial class Menu
{
    public override bool ContainsPoint(int x, int y) => PointInside(x, y, WinLeft, WinTop, WinWidth, WinHeight);

    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || !Visible || !ContainsPoint(x, y))
        {
            return false;
        }

        UIComponent? child = TopWheelChild(x, y);
        return (child is not null && child.CheckMouseWheel(steps, shift, x, y)) || ScrollOwnedBar(steps);
    }

    public override int WheelStepHeight(int x, int y) => Visible && ContainsPoint(x, y) ? ChildStepHeight(x, y) : 0;
}

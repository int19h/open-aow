using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

public sealed partial class Panel
{
    public override bool ContainsPoint(int x, int y)
    {
        SizedRectangle absolute = AbsoluteArea();
        return PointInside(x, y, absolute.Left, absolute.Top, absolute.Width, absolute.Height);
    }

    // Child hit tests read AbsoluteLeft and AbsoluteTop so the panel's coordinates stay fixed.
    // A wheel that nobody handles is not consumed, so a book page can still turn.
    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || !Visible)
        {
            return false;
        }

        SizedRectangle absolute = AbsoluteArea();
        UIComponent? child = TopWheelChild(x, y);
        return (child is not null && child.CheckMouseWheel(steps, shift, x, y)) || (PointInside(x, y, absolute.Left, absolute.Top, WinWidth, WinHeight) && ScrollOwnedBar(steps));
    }

    public override int WheelStepHeight(int x, int y) => Visible && ContainsPoint(x, y) ? ChildStepHeight(x, y) : 0;
}

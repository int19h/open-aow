
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

public partial class ListBox
{
    public override bool ContainsPoint(int x, int y) => WindowOrNull is not null && PointInside(x, y, Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth - _scrollWidth, WinHeight);

    // A linked bar with room to move scrolls even when it is hidden, so shared columns stay together.
    // A bar with no room, or no bar when every item fits, leaves the wheel for the parent.
    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || !ContainsPoint(x, y))
        {
            return false;
        }

        VerticalScrollBar? bar = WheelScrollBar ?? _verticalScrollBar;
        if (bar is not null)
        {
            if (!bar.HasWheelRange())
            {
                return false;
            }

            bar.ScrollSteps(steps);
            return true;
        }

        int limit = _items.Count - VisibleRows;
        if (limit < 0)
        {
            limit = 0;
        }

        if (limit == 0)
        {
            return false;
        }

        int next = FirstShownItem - steps;
        if (next < 0)
        {
            next = 0;
        }

        if (next > limit)
        {
            next = limit;
        }

        if (next != FirstShownItem)
        {
            FirstShownItem = next;
            IsDrawn = false;
        }

        return true;
    }

    public override int WheelStepHeight(int x, int y)
        => !ContainsPoint(x, y) ? 0
            : (WheelScrollBar ?? _verticalScrollBar) is { } bar ? (bar.HasWheelRange() ? ItemHeight * bar.SmallChange : 0)
            : _items.Count > VisibleRows ? ItemHeight : 0;
}

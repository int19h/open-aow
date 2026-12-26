using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

public sealed partial class HtmlMemo
{
    public override bool WantsMouseWheel => Visible;

    public override bool ContainsPoint(int x, int y)
    {
        int left = WinLeft;
        int top = WinTop;
        if (WindowOrNull is not null)
        {
            left += _window.AbsoluteLeft;
            top += _window.AbsoluteTop;
        }

        return PointInside(x, y, left, top, WinWidth, WinHeight);
    }

    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || !ContainsPoint(x, y))
        {
            return false;
        }

        VerticalScrollBar? bar = WheelScrollBar ?? _verticalScrollBar;
        if (bar is null || !bar.HasWheelRange())
        {
            return false;
        }

        bar.ScrollSteps(steps);
        _topItem = bar.Position;
        return true;
    }

    public override int WheelStepHeight(int x, int y)
        => ContainsPoint(x, y) ? BarStepHeight(WheelScrollBar ?? _verticalScrollBar, areaHeight: WinHeight) : 0;
}

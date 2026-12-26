
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

public sealed partial class Memo
{
    // A memo with CaptureInput clear still takes the wheel. The world map intro text is one of those.
    public override bool WantsMouseWheel => Visible;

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
        return true;
    }

    public override int WheelStepHeight(int x, int y)
        => ContainsPoint(x, y) && (WheelScrollBar ?? _verticalScrollBar) is { } bar && bar.HasWheelRange() ? ItemHeight * bar.SmallChange : 0;
}

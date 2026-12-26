using Aow.Rtl;

namespace Aow.Game.UI.Controls;

public sealed partial class VerticalScrollBar
{
    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || !ContainsPoint(x, y))
        {
            return false;
        }

        ScrollSteps(steps);
        return true;
    }
}

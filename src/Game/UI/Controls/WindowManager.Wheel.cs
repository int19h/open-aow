using Aow.Rtl;

namespace Aow.Game.UI.Controls;

public sealed partial class WindowManager
{
    // The topmost visible window at or above the overlay that contains the pointer gets the wheel.
    // A window under it does not, including when the upper window handles nothing.
    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y)
    {
        if (steps == 0 || WindowUnder(x, y) is not { } window)
        {
            return false;
        }

        _ = window.CheckMouseWheel(steps, shift, x, y);
        return true;
    }

    public override int WheelStepHeight(int x, int y) => WindowUnder(x, y)?.WheelStepHeight(x, y) ?? 0;

    public override bool TurnsPagesAt(int x, int y) => WindowUnder(x, y) is { } window && window.TurnsPagesAt(x, y);

    /// <summary>The topmost visible window at the point, or null where there is none or a modal window keeps the pointer.</summary>
    public UIComponent? WindowUnder(int x, int y)
    {
        foreach (UIComponent? slot in Enumerable.Reverse(Children))
        {
            // No slot of the child list is empty.
            UIComponent child = slot;
            if (child.Priority < _overlayPriority || !child.Visible)
            {
                continue;
            }

            if (!child.ContainsPoint(x, y))
            {
                if (child is WindowControl { Modal: true })
                {
                    return null;
                }

                continue;
            }

            return child;
        }

        return null;
    }
}

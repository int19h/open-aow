using Aow.Rtl;

namespace Aow.Game.UI.Windows;

public sealed partial class BookWindow
{
    protected override bool OneWheelTurnPerEvent => true;

    // A page turn in progress keeps the wheel. It does not cancel the animation and it does not turn again.
    public override bool CheckMouseWheel(int steps, ShiftStates shift, int x, int y) => (Animating && PointInside(x, y, WinLeft, WinTop, WinWidth, WinHeight)) || base.CheckMouseWheel(steps, shift, x, y);
}

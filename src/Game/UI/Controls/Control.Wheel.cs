namespace Aow.Game.UI.Controls;

public partial class Control
{
    public override bool ContainsPoint(int x, int y) => WindowOrNull is not null && PointInside(x, y, _window.AbsoluteLeft + WinLeft, _window.AbsoluteTop + WinTop, WinWidth, WinHeight);
}

using System.Collections.Immutable;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Controls;

/// <summary>
/// Larger areas for a finger around controls that are too small for it (issue 778). The controls keep their look and
/// their size. A press beside one of them goes to the nearest one as a press on its edge. The mouse has no such
/// areas, also on a phone or a tablet. A window asks <see cref="Press"/>, <see cref="Move"/> and
/// <see cref="Release"/> for the point that it gives to its controls.
/// </summary>
public sealed class TouchAreas(ImmutableArray<Control> controls)
{
    // The area reaches this far from the edges of the control, so a slider of nine rows takes a finger on 57 rows.
    private const int Reach = 24;

    // The control that has the press from outside its edges, until the release.
    private Control? _pressed;

    public (int X, int Y) Press(BaseWindow window, int x, int y)
    {
        _pressed = General.IsTouch && !HasOwnControl(window, x, y)
            ? controls.Where(control => IsShown(control, window) && Distance(control, x, y) <= Reach).MinBy(control => Distance(control, x, y))
            : null;
        return Move(x, y);
    }

    /// <summary>A finger that leaves the area leaves the control too, as the mouse does at the edge.</summary>
    public (int X, int Y) Move(int x, int y)
        => _pressed is { } control && Distance(control, x, y) <= Reach ? NearestPoint(control, x, y) : (x, y);

    public (int X, int Y) Release(int x, int y)
    {
        (int X, int Y) point = Move(x, y);
        _pressed = null;
        return point;
    }

    // A control under the finger keeps its press. A text or a picture beside a small control does not.
    private static bool HasOwnControl(UIComponent owner, int x, int y)
        => owner.Children.Any(child => child.Visible && child.CaptureInput && child.ContainsPoint(x, y)
            && (child is BaseWindow ? HasOwnControl(child, x, y) : child is not (Label or Image or Frame)));

    // A control of a hidden panel is itself visible.
    private static bool IsShown(UIComponent control, BaseWindow window)
    {
        for (UIComponent? component = control; component is not null && component != window; component = component.OwnerComponent)
        {
            if (!component.Visible)
            {
                return false;
            }
        }

        return true;
    }

    private static int Distance(Control control, int x, int y)
    {
        (int nearestX, int nearestY) = NearestPoint(control, x, y);
        return Math.Max(Math.Abs(x - nearestX), Math.Abs(y - nearestY));
    }

    private static (int X, int Y) NearestPoint(Control control, int x, int y)
    {
        int left = control.Window.AbsoluteLeft + control.WinLeft;
        int top = control.Window.AbsoluteTop + control.WinTop;
        return (Math.Clamp(x, left, left + control.WinWidth - 1), Math.Clamp(y, top, top + control.WinHeight - 1));
    }
}

using System.Collections.Immutable;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Controls;

/// <summary>
/// Larger areas for a finger around controls that are too small for it (issue 778). The controls keep their look and
/// their size. A press beside one of them goes to the nearest one as a press on its edge. The mouse has no such
/// areas, also on a phone or a tablet. <see cref="Window.TouchAreas"/> has the areas of a window. It asks
/// <see cref="Press"/>, <see cref="Move"/> and <see cref="Release"/> for the point that it gives to its controls.
/// </summary>
public sealed class TouchAreas(ImmutableArray<Control> controls)
{
    // The area reaches this far from the edges of the control, so a slider of nine rows takes a finger on 57 rows.
    private const int Reach = 24;

    // The control that has the press from outside its edges, until the release.
    private (Control Control, BaseWindow Window)? _pressed;

    public (int X, int Y) Press(BaseWindow window, int x, int y)
    {
        _pressed = null;
        if (General.IsTouch && window.ContainsPoint(x, y) && !HasOwnControl(window, x, y)
            && controls.Where(control => Reaches(control, window, x, y)).MinBy(control => Distance(control, x, y)) is { } nearest)
        {
            _pressed = (nearest, window);
            return NearestPoint(nearest, x, y);
        }

        return (x, y);
    }

    /// <summary>
    /// A finger that leaves the area leaves the control too, as the mouse does at the edge. The grip of a slider
    /// follows the finger itself, or it stops before the last values.
    /// </summary>
    public (int X, int Y) Move(int x, int y)
        => _pressed is (not ScrollBar and var control, var window) && Reaches(control, window, x, y) ? NearestPoint(control, x, y) : (x, y);

    /// <summary>Forgets the press of a window that goes away.</summary>
    public void Forget() => _pressed = null;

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

    private static bool Reaches(Control control, BaseWindow window, int x, int y)
        => TakesPress(control, window) && Distance(control, x, y) <= Reach;

    // A control without an area has no nearest point. One that the window does not show, or that it gives no press,
    // gets none from here either. A control of a hidden panel is itself visible, so every panel counts.
    private static bool TakesPress(Control control, BaseWindow window)
    {
        if (control is not { WinWidth: > 0, WinHeight: > 0 } || !window.Visible)
        {
            return false;
        }

        UIComponent? component = control;
        while (component != window && component is { Visible: true, CaptureInput: true })
        {
            component = component.OwnerComponent;
        }

        return component == window;
    }

    private static int Distance(Control control, int x, int y)
    {
        (int nearestX, int nearestY) = NearestPoint(control, x, y);
        return Math.Max(Math.Abs(x - nearestX), Math.Abs(y - nearestY));
    }

    private static (int X, int Y) NearestPoint(Control control, int x, int y)
    {
        int left = control.AbsoluteLeft;
        int top = control.AbsoluteTop;
        return (Math.Clamp(x, left, left + control.WinWidth - 1), Math.Clamp(y, top, top + control.WinHeight - 1));
    }
}

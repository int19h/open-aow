using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Issue 735. While a window is shorter than its first layout, a cover gives a point to a smaller
// control that takes a press when the two rectangles did not overlap in that layout.
internal static class ShortScreenHits
{
    internal static bool YieldsToSmallerAction(UIComponent parent, UIComponent child, int childIndex, int x, int y)
    {
        Window? window = OwningWindow(parent);
        if (window is null || window.LaidOutHeight == 0 || window.LaidOutHeight <= window.WinHeight)
        {
            return false;
        }

        UIComponent? claimer = TopmostContaining(child, x, y);
        if (claimer?.FirstLayout is not { HasSize: true })
        {
            return false;
        }

        for (int i = childIndex - 1; i >= 0; i--)
        {
            if (SmallerActionIn(window, control: parent.Children[i]!, x, y, claimer))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SmallerActionIn(Window window, UIComponent control, int x, int y, UIComponent claimer)
    {
        if (!control.Visible || !control.CaptureInput)
        {
            return false;
        }

        for (int i = control.Children.Count - 1; i >= 0; i--)
        {
            if (SmallerActionIn(window, control: control.Children[i]!, x, y, claimer))
            {
                return true;
            }
        }

        if (!control.TakesPress || !control.ContainsPoint(x, y))
        {
            return false;
        }

        if (control.FirstLayout is not { HasSize: true } layout)
        {
            return false;
        }

        UIComponent.LayoutRectangle claim = claimer.FirstLayout!.Value;
        long claimArea = (long)claim.Width * claim.Height;
        long area = (long)layout.Width * layout.Height;
        // A button that slid onto another button stays on top. It yields only when it kept its
        // place and a smaller control moved onto it.
        return area < claimArea
            && !Rectangle(window, control: claimer, design: true).Intersect(Rectangle(window, control: control, design: true), result: out _)
            && (!claimer.TakesPress || (!Moved(window, control: claimer) && Moved(window, control)));
    }

    private static bool Moved(Window window, UIComponent control)
    {
        Rect design = Rectangle(window, control, design: true);
        Rect current = Rectangle(window, control, design: false);
        return design.Left != current.Left || design.Top != current.Top || design.Right != current.Right || design.Bottom != current.Bottom;
    }

    private static Rect Rectangle(Window window, UIComponent control, bool design)
    {
        (int left, int top) = WindowPoint(window, control, design);
        int width = design ? control.FirstLayout!.Value.Width : control.WinWidth;
        int height = design ? control.FirstLayout!.Value.Height : control.WinHeight;
        return new(left, top, left + width, top + height);
    }

    // One sum of the owner's coordinates up to the window. The design sum uses the first layout.
    private static (int Left, int Top) WindowPoint(Window window, UIComponent control, bool design)
    {
        int left = 0;
        int top = 0;
        for (UIComponent? current = control; current is not null && !ReferenceEquals(current, window); current = current.OwnerComponent)
        {
            if (design && current.FirstLayout is { } layout)
            {
                left += layout.Left;
                top += layout.Top;
            }
            else
            {
                left += current.WinLeft;
                top += current.WinTop;
            }
        }

        return (left, top);
    }

    private static UIComponent? TopmostContaining(UIComponent control, int x, int y)
    {
        if (!control.Visible || !control.CaptureInput)
        {
            return null;
        }

        for (int i = control.Children.Count - 1; i >= 0; i--)
        {
            UIComponent? found = TopmostContaining(control.Children[i]!, x, y);
            if (found is not null)
            {
                return found;
            }
        }

        return control.ContainsPoint(x, y) ? control : null;
    }

    private static Window? OwningWindow(UIComponent control)
    {
        for (UIComponent? current = control; current is not null; current = current.OwnerComponent)
        {
            if (current is Window window)
            {
                return window;
            }
        }

        return null;
    }
}

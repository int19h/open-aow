using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Issue 735. A short screen clamps a window and a bottom-aligned control moves onto a control that
// stayed put. The hit test then gives the press to whichever child is later in the list. While the
// window is shorter than the height of its first layout, a smaller control that takes a press wins
// a point the two did not share in that layout. Child order, and so the draw order, stays as it is.
internal static class ShortScreenHits
{
    private sealed class Entry
    {
        public required UIComponent Control { get; init; }

        public int Left { get; init; }

        public int Top { get; init; }

        public int Width { get; set; }

        public int Height { get; set; }

        public bool HasSize { get; set; }
    }

    private sealed class DesignMap
    {
        public int LaidOutHeight { get; set; }

        private readonly List<Entry> _entries = [];

        public Entry? Find(UIComponent control)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (ReferenceEquals(entry.Control, control))
                {
                    return entry;
                }
            }

            return null;
        }

        public void Add(UIComponent control)
            => _entries.Add(new Entry { Control = control, Left = control.WinLeft, Top = control.WinTop });
    }

    // One map per window. The windows live for the session, and the lookup is by reference.
    private static readonly EphemeronList<Window, DesignMap> s_designs = new();

    internal static void RememberOrigin(UIComponent control)
    {
        Window? window = OwningWindow(control);
        if (window is null)
        {
            return;
        }

        DesignMap map = s_designs.GetOrAdd(window, create: () => new DesignMap());
        if (ReferenceEquals(control, window))
        {
            if (map.LaidOutHeight == 0 && window.WinHeight > 0)
            {
                map.LaidOutHeight = window.WinHeight;
            }

            return;
        }

        if (map.Find(control) is null)
        {
            map.Add(control);
        }
    }

    internal static void RememberSize(UIComponent control)
    {
        Window? window = OwningWindow(control);
        if (window is null || ReferenceEquals(control, window))
        {
            return;
        }

        Entry? entry = s_designs.Find(window)?.Find(control);
        if (entry is null || entry.HasSize || control.WinWidth <= 0 || control.WinHeight <= 0)
        {
            return;
        }

        entry.Width = control.WinWidth;
        entry.Height = control.WinHeight;
        entry.HasSize = true;
    }

    // True when this child contains the point and a smaller press target under it contains the
    // same point, and the two rectangles do not overlap in the first layout. The caller leaves the
    // child unasked.
    internal static bool YieldsToSmallerAction(UIComponent parent, UIComponent child, int childIndex, int x, int y)
    {
        Window? window = OwningWindow(parent);
        if (window is null)
        {
            return false;
        }

        DesignMap? map = s_designs.Find(window);
        if (map is null || map.LaidOutHeight <= window.WinHeight)
        {
            return false;
        }

        UIComponent? claimer = TopmostContaining(child, x, y);
        if (claimer is null)
        {
            return false;
        }

        Entry? claim = map.Find(claimer);
        if (claim is not { HasSize: true } || claim.Width <= 0 || claim.Height <= 0)
        {
            return false;
        }

        long claimArea = (long)claim.Width * claim.Height;
        bool claimerMoved = Moved(map, window, entry: claim);
        for (int i = childIndex - 1; i >= 0; i--)
        {
            UIComponent earlier = parent.Children[i]!;
            if (SmallerActionIn(map, window, control: earlier, x, y, claimArea, claim, claimerIsAction: IsAction(claimer), claimerMoved: claimerMoved))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SmallerActionIn(
        DesignMap map,
        Window window,
        UIComponent control,
        int x,
        int y,
        long claimArea,
        Entry claim,
        bool claimerIsAction,
        bool claimerMoved)
    {
        if (!control.Visible || !control.CaptureInput)
        {
            return false;
        }

        for (int i = control.Children.Count - 1; i >= 0; i--)
        {
            if (SmallerActionIn(
                map,
                window,
                control: control.Children[i]!,
                x,
                y,
                claimArea,
                claim,
                claimerIsAction: claimerIsAction,
                claimerMoved: claimerMoved))
            {
                return true;
            }
        }

        if (!IsAction(control) || !control.ContainsPoint(x, y))
        {
            return false;
        }

        Entry? entry = map.Find(control);
        if (entry is not { HasSize: true } || entry.Width <= 0 || entry.Height <= 0)
        {
            return false;
        }

        // A button that slid onto another button stays on top. A button yields only when it kept
        // its layout place and a smaller control moved onto it, as the spell ribbon does.
        long area = (long)entry.Width * entry.Height;
        return area < claimArea
            && !DesignOverlaps(map, window, claim, earlier: entry)
            && (!claimerIsAction || (!claimerMoved && Moved(map, window, entry)));
    }

    private static bool Moved(DesignMap map, Window window, Entry entry)
    {
        (int left, int top) = WindowPoint(map, window, entry.Control);
        int currentLeft = 0;
        int currentTop = 0;
        for (UIComponent? current = entry.Control; current is not null && !ReferenceEquals(current, window); current = current.OwnerComponent)
        {
            currentLeft += current.WinLeft;
            currentTop += current.WinTop;
        }

        return left != currentLeft || top != currentTop || entry.Width != entry.Control.WinWidth || entry.Height != entry.Control.WinHeight;
    }

    private static bool DesignOverlaps(DesignMap map, Window window, Entry claim, Entry earlier)
    {
        (int claimLeft, int claimTop) = WindowPoint(map, window, claim.Control);
        (int earlierLeft, int earlierTop) = WindowPoint(map, window, earlier.Control);
        return claimLeft < earlierLeft + earlier.Width
            && earlierLeft < claimLeft + claim.Width
            && claimTop < earlierTop + earlier.Height
            && earlierTop < claimTop + claim.Height;
    }

    private static (int Left, int Top) WindowPoint(DesignMap map, Window window, UIComponent control)
    {
        int left = 0;
        int top = 0;
        for (UIComponent? current = control; current is not null && !ReferenceEquals(current, window); current = current.OwnerComponent)
        {
            Entry? entry = map.Find(current);
            if (entry is null)
            {
                left += current.WinLeft;
                top += current.WinTop;
            }
            else
            {
                left += entry.Left;
                top += entry.Top;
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

    private static bool IsAction(UIComponent control)
        => control is BaseButton
            or TurnButton
            or HorizontalScrollBar
            or VerticalScrollBar
            or Gauge
            or Edit
            or ComboBox
            or ListBox
            or Memo
            or MenuBar
            or TabPanel
            or Scanner
            or Label;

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

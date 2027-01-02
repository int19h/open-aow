using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

/// <summary>The place and the size of a window that is bound to the right edge of the image.</summary>
public readonly record struct WindowPlace(AlignHeight AlignHeight, int RightOffset, int TopOffset, int BottomOffset, int Width, int Height)
{
    public static WindowPlace Of(Window window)
        => new(window.Alignment.AlignHeight, window.Alignment.RightOffset, window.Alignment.TopOffset, window.Alignment.BottomOffset, window.WinWidth, window.WinHeight);

    /// <summary>The rectangle of the registry for a window that is bound to the upper edge.</summary>
    public Rect FromTop => new(RightOffset, TopOffset, Width, Height);

    /// <summary>The rectangle of the registry for a window that is bound to the lower edge.</summary>
    public Rect FromBottom => new(RightOffset, BottomOffset, Width, Height);

    /// <summary>
    /// The same place on an image that can be smaller than the one where the player chose it. The whole window is on the
    /// image and above the bottom bar. A window at the lower edge moves above the bar itself, so its offset stays.
    /// </summary>
    public WindowPlace FitInto(WindowManager manager)
    {
        int rows = manager.WinHeight - manager.BorderBottom;
        int width = Math.Min(Width, val2: manager.WinWidth);
        int height = Math.Min(Height, val2: rows);
        int rightOffset = Math.Clamp(RightOffset, min: 0, max: manager.WinWidth - width);
        return AlignHeight == AlignHeight.Bottom
            ? this with { RightOffset = rightOffset, BottomOffset = Math.Clamp(BottomOffset, min: 0, max: manager.WinHeight - height), Width = width, Height = height }
            : this with { RightOffset = rightOffset, TopOffset = Math.Clamp(TopOffset, min: 0, max: rows - height), Width = width, Height = height };
    }

    /// <summary>The same place with the smallest and the largest size of the window, which the window takes itself.</summary>
    public WindowPlace LimitedTo(Window window)
    {
        int width = Math.Max(Width, val2: window.MinWidth), height = Math.Max(Height, val2: window.MinHeight);
        return this with
        {
            Width = window.MaxWidth > 0 ? Math.Min(width, val2: window.MaxWidth) : width,
            Height = window.MaxHeight > 0 ? Math.Min(height, val2: window.MaxHeight) : height,
        };
    }

    public void ApplyTo(Window window)
    {
        window.Alignment.AlignHeight = AlignHeight;
        window.Alignment.RightOffset = RightOffset;
        window.Alignment.TopOffset = TopOffset;
        window.Alignment.BottomOffset = BottomOffset;
        window.WinWidth = Width;
        window.WinHeight = Height;
        window.Aligned = false;
    }
}

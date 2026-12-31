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

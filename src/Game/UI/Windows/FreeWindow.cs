using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

/// <summary>
/// A window that the game places until the player moves it or changes its size. Then it is bound to the left edge of the
/// image. A reset of the layout gives it the place of the game again, and on a full image the one of the player follows.
/// </summary>
/// <param name="window">The window.</param>
/// <param name="isBoundToBottom">The place counts from the lower edge of the image, and not from the upper one.</param>
/// <param name="height">The height to keep, when a window can have another one for a while.</param>
public sealed class FreeWindow(Window window, bool isBoundToBottom = false, Func<int>? height = null)
{
    // The rectangle of the player can be larger than the image of today. The window then has one that fits.
    private Rect? _chosenPlace;
    private Rect _fittedPlace;

    // The image was small at the last reset. What the player does with the window there is no place for a full image.
    private bool _isImageSmall;

    /// <summary>The place that the player gave the window on a full image, or null when it has the one of the game.</summary>
    public Rect? PlayerPlace
    {
        get
        {
            if (_isImageSmall)
            {
                return _chosenPlace;
            }

            if (window.Alignment.AlignWidth != AlignWidth.Left)
            {
                return null;
            }

            Rect place = PresentPlace;
            return place.Equals(_fittedPlace) ? _chosenPlace : place;
        }
    }

    private Rect PresentPlace => new(
        window.Alignment.LeftOffset,
        isBoundToBottom ? window.Alignment.BottomOffset : window.Alignment.TopOffset,
        window.WinWidth,
        height?.Invoke() ?? window.WinHeight);

    /// <summary>The window has the place from the end of the last run.</summary>
    public void KeepPlace()
    {
        _isImageSmall = false;
        _chosenPlace = window.Alignment.AlignWidth == AlignWidth.Left ? PresentPlace : null;
        _fittedPlace = PresentPlace;
    }

    public void ForgetPlace()
    {
        _chosenPlace = null;
        _fittedPlace = PresentPlace;
    }

    public void BeginReset() => _chosenPlace = PlayerPlace;

    public void FinishReset(WindowManager manager)
    {
        _isImageSmall = manager.IsSmallImage;
        if (_isImageSmall || _chosenPlace is not { } place)
        {
            return;
        }

        int rows = manager.WinHeight - manager.BorderBottom;
        int fittedWidth = Math.Min(place.Right, val2: manager.WinWidth);
        int fittedHeight = Math.Min(place.Bottom, val2: rows);
        window.Alignment.AlignWidth = AlignWidth.Left;
        window.Alignment.LeftOffset = Math.Clamp(place.Left, min: 0, max: manager.WinWidth - fittedWidth);
        if (isBoundToBottom)
        {
            window.Alignment.BottomOffset = Math.Clamp(place.Top, min: 0, max: manager.WinHeight - fittedHeight);
        }
        else
        {
            window.Alignment.AlignHeight = AlignHeight.Top;
            window.Alignment.TopOffset = Math.Clamp(place.Top, min: 0, max: rows - fittedHeight);
        }

        window.WinWidth = fittedWidth;
        window.WinHeight = fittedHeight;
        window.Aligned = false;
        _fittedPlace = PresentPlace;
    }
}

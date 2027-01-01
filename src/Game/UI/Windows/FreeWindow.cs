using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

/// <summary>
/// A window that the game places until the player moves it or changes its size. Then it is bound to the left edge of the
/// image. A reset of the layout gives it the place of the game again, and the one of the player follows.
/// </summary>
public sealed class FreeWindow
{
    private readonly Window _window;
    private readonly bool _isBoundToBottom;
    private readonly bool _isFixedOnSmallImage;
    private readonly Func<int>? _height;

    /// <param name="window">The window.</param>
    /// <param name="isBoundToBottom">The place counts from the lower edge of the image, and not from the upper one.</param>
    /// <param name="isFixedOnSmallImage">The small layout of the window gives it its place, and the player cannot move it there.</param>
    /// <param name="height">The height to keep, when a window can have another one for a while.</param>
    public FreeWindow(Window window, bool isBoundToBottom = false, bool isFixedOnSmallImage = false, Func<int>? height = null)
    {
        _window = window;
        _isBoundToBottom = isBoundToBottom;
        _isFixedOnSmallImage = isFixedOnSmallImage;
        _height = height;

        // Only the mouse and the finger of the player raise these two. A window that the game fits into the image does not.
        window.Changed += (_, _) => NotePlace();
        window.Resized += (_, _) => NotePlace();
    }

    /// <summary>
    /// The place that the player gave the window, or null when it has the one of the game. It can be larger than the image
    /// of today. The window then has one that fits.
    /// </summary>
    public Rect? PlayerPlace { get; private set; }

    private int Height => _height?.Invoke() ?? _window.WinHeight;

    /// <summary>The window has the place from the end of the last run.</summary>
    public void KeepPlace()
    {
        Alignment alignment = _window.Alignment;
        PlayerPlace = alignment.AlignWidth == AlignWidth.Left
            ? new(alignment.LeftOffset, _isBoundToBottom ? alignment.BottomOffset : alignment.TopOffset, _window.WinWidth, Height)
            : null;
    }

    public void ForgetPlace() => PlayerPlace = null;

    public void FinishReset(WindowManager manager)
    {
        if (PlayerPlace is not { } place || (_isFixedOnSmallImage && manager.IsSmallImage))
        {
            return;
        }

        int rows = manager.WinHeight - manager.BorderBottom;
        int fittedWidth = Math.Min(place.Right, val2: manager.WinWidth);
        int fittedHeight = Math.Min(place.Bottom, val2: rows);
        Alignment alignment = _window.Alignment;
        alignment.AlignWidth = AlignWidth.Left;
        alignment.LeftOffset = Math.Clamp(place.Left, min: 0, max: manager.WinWidth - fittedWidth);
        if (_isBoundToBottom)
        {
            alignment.BottomOffset = Math.Clamp(place.Top, min: 0, max: manager.WinHeight - fittedHeight);
        }
        else
        {
            alignment.AlignHeight = AlignHeight.Top;
            alignment.TopOffset = Math.Clamp(place.Top, min: 0, max: rows - fittedHeight);
        }

        _window.WinWidth = fittedWidth;
        _window.WinHeight = fittedHeight;
        _window.Aligned = false;
    }

    private void NotePlace()
        => PlayerPlace = new(
            _window.WinLeft,
            _isBoundToBottom ? _window.WindowManager.WinHeight - _window.WinTop - _window.WinHeight : _window.WinTop,
            _window.WinWidth,
            Height);
}

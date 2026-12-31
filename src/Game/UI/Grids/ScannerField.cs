using System.Collections.Immutable;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Grids;

/// <summary>
/// The small map of a side panel that is higher than wide, on a small image (issue 778). The map keeps the proportions
/// that it has in the lowest panel of a full image. It is in the middle of the panel, and paper fills the rows above and
/// below it.
/// </summary>
public sealed class ScannerField
{
    private const int MiddlePercent = 50;

    private readonly Scanner _scanner;
    private readonly Frame _frame;

    private readonly ImmutableArray<UIComponent> _attached;

    // The controls that the frame surrounds. The upper edge of a map with attached controls lies under the frame.
    private readonly ImmutableArray<UIComponent> _framed;

    // The rows from the edges of the panel to the framed controls on a full image.
    private int _fullTop;
    private int _fullBottom;

    /// <param name="scanner">The small map.</param>
    /// <param name="frame">The frame around the map and the paper. Its lines surround the attached controls.</param>
    /// <param name="attached">The controls that keep their distance to the map.</param>
    public ScannerField(Scanner scanner, Frame frame, params ImmutableArray<UIComponent> attached)
    {
        _scanner = scanner;
        _frame = frame;
        _attached = attached;
        _framed = attached.IsEmpty ? [scanner] : attached;
        frame.Drawn += (_, e) => DrawPaper(e.Surface);
    }

    /// <summary>A part of the small layout of the panel.</summary>
    /// <param name="fullHeight">The height of the panel for which the layout of the controls is made.</param>
    public void Arrange(int fullHeight)
    {
        _fullTop = _framed.Where(static control => control.Alignment.AlignHeight != AlignHeight.Bottom).Min(static control => control.Alignment.TopOffset);
        _fullBottom = _framed.Where(static control => control.Alignment.AlignHeight != AlignHeight.Top).Min(static control => control.Alignment.BottomOffset);
        _scanner.WinHeight = fullHeight - _scanner.Alignment.TopOffset - _scanner.Alignment.BottomOffset;
        _scanner.Alignment.AlignHeight = AlignHeight.Top;
        foreach (UIComponent control in _attached.Prepend(_scanner))
        {
            if (control.Alignment.AlignHeight == AlignHeight.Bottom)
            {
                control.Alignment.BottomOffsetPercent = MiddlePercent;
                control.Alignment.BottomOffset -= fullHeight / 2;
            }
            else
            {
                control.Alignment.TopOffsetPercent = MiddlePercent;
                control.Alignment.TopOffset -= fullHeight / 2;
            }
        }
    }

    private void DrawPaper(LockedSurface lockedSurface)
    {
        Window window = (Window)_frame.Window;
        if (window.WindowManagerOrNull is not { IsSmallImage: true } || window.CutRows > 0 || _scanner.FogImageLibrary is not { } library)
        {
            return;
        }

        int left = window.AbsoluteLeft + _framed.Min(static control => control.WinLeft);
        int right = window.AbsoluteLeft + _framed.Max(static control => control.WinLeft + control.WinWidth);
        int top = window.AbsoluteTop + _fullTop;
        int bottom = window.AbsoluteTop + window.WinHeight - _fullBottom;
        int fieldTop = window.AbsoluteTop + _framed.Min(static control => control.WinTop);
        int fieldBottom = window.AbsoluteTop + _framed.Max(static control => control.WinTop + control.WinHeight);

        // The frame has a line above the attached controls. The line goes with them.
        if (!_attached.IsEmpty)
        {
            _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(lockedSurface, sourceRectangle: new Rect(left, top, right, top + 1), destination: lockedSurface, left, fieldTop);
        }

        LibraryImage paper = ImageDraw.Required(library, index: 0);
        Fill(top, end: fieldTop);
        Fill(fieldBottom, end: bottom);

        void Fill(int start, int end)
        {
            LockedSurface surface = lockedSurface;
            if (start >= end || !surface.TryNarrowClip(new Rect(left, start, right, end)))
            {
                return;
            }

            // The map has the same paper where nothing is explored, and its pieces start at its corner.
            int mapLeft = window.AbsoluteLeft + _scanner.WinLeft;
            int mapTop = window.AbsoluteTop + _scanner.WinTop;
            for (int x = mapLeft - PiecesBefore(mapLeft - left, size: paper.Width); x < right; x += paper.Width)
            {
                for (int y = mapTop - PiecesBefore(mapTop - start, size: paper.Height); y < end; y += paper.Height)
                {
                    paper.ShowClipped(x, y, lockedSurface: surface);
                }
            }
        }

        static int PiecesBefore(int distance, int size) => distance > 0 ? (distance + size - 1) / size * size : 0;
    }
}

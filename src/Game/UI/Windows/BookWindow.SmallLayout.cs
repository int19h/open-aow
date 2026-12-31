using System.Collections.Immutable;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// The book on a small image (issue 778). The window keeps the rows of the book that have content. The bookmarks move
// from the lower edge to the sides, where they are attached to the pages.
public sealed partial class BookWindow
{
    // The rows of the window down to the lower edge of the book. Only bookmarks are below them.
    private const int BookHeight = 400;

    // The rows above the pages. A lower image takes these first, and the rest at the lower edge.
    private const int RowsAbovePages = 11;

    // The rows below the corners of the pages. An image that takes more moves the corners up with it.
    private const int RowsBelowCorners = 82;

    // The first column of the left page and the first one beside the right page, in the full window.
    private const int LeftPageEdge = 27;
    private const int RightPageEdge = 572;

    // The room at each side for the part of a bookmark that sticks out of the book.
    private const int BookmarkRoom = 34;

    private const int FirstBookmarkTop = 40;
    private const int BookmarkDistance = 46;
    private const int BookmarkGroupGap = 14;

    private readonly record struct SmallBook(int SideRoom, int RowsCutAbove, int RowsCutBelow, int Height)
    {
        // The rows that the pages lose. The corners of the pages move up by them.
        public int RowsLostOnPages => Math.Max(0, RowsCutBelow - RowsBelowCorners);
    }

    // Nothing while the book has its full layout.
    private SmallBook? _smallBook;

    private BookmarkPictures? _bookmarkPictures;
    private ImmutableArray<ImmutableArray<Button>> _leftBookmarks = [];
    private ImmutableArray<ImmutableArray<Button>> _rightBookmarks = [];

    // The place of the left page in the window, where a page turn starts.
    private int PageLeft => BorderWidth + (_smallBook?.SideRoom ?? 0);
    private int PageTop => BorderHeight - (_smallBook?.RowsCutAbove ?? 0);

    /// <summary>The rows that a small image takes from the pages, for a dialog that arranges its own controls on them.</summary>
    internal int RowsLostOnPages => _smallBook?.RowsLostOnPages ?? 0;

    /// <summary>
    /// Gives the book its layout for a small image. It has the buttons that are bookmarks, by the side that they
    /// move to and in groups from the top to the bottom.
    /// </summary>
    public void SetBookmarks(ImmutableArray<ImmutableArray<Button>> left, ImmutableArray<ImmutableArray<Button>> right)
    {
        _leftBookmarks = left;
        _rightBookmarks = right;
        SmallLayout = ArrangeSmall;
    }

    private void ArrangeSmall()
    {
        int height = Math.Min(BookHeight, WindowManager.WinHeight);
        int cutAbove = Math.Min(BookHeight - height, RowsAbovePages);
        SmallBook book = new(
            SideRoom: Math.Clamp((WindowManager.WinWidth - WinWidth) / 2, 0, BookmarkRoom),
            RowsCutAbove: cutAbove,
            RowsCutBelow: WinHeight - cutAbove - height,
            Height: height);
        _smallBook = book;
        WinWidth += 2 * book.SideRoom;
        MinWidth = WinWidth;
        WinHeight = height;
        MinHeight = height;
        foreach (UIComponent child in Children)
        {
            MoveAcross(child, book);
            MoveDown(child, book);
        }

        _bookmarkPictures ??= new BookmarkPictures(ImageLibraryFrame!);
        PlaceBookmarks(_leftBookmarks, pictures: _bookmarkPictures.Left, left: Math.Max(0, LeftPageEdge + book.SideRoom - BookmarkLength));
        PlaceBookmarks(_rightBookmarks, pictures: _bookmarkPictures.Right, left: Math.Min(Math.Min(WinWidth, WindowManager.WinWidth) - BookmarkLength, RightPageEdge + book.SideRoom));
    }

    // The length of a ribbon, which is the width of the turned picture.
    private const int BookmarkLength = 61;

    private static void PlaceBookmarks(ImmutableArray<ImmutableArray<Button>> groups, InterfaceImageLibrary pictures, int left)
    {
        int top = FirstBookmarkTop;
        foreach (ImmutableArray<Button> group in groups)
        {
            foreach (Button bookmark in group)
            {
                bookmark.ImageLibraryIcon = pictures;
                bookmark.Alignment.AlignWidth = AlignWidth.None;
                bookmark.Alignment.AlignHeight = AlignHeight.None;
                bookmark.WinLeft = left;
                bookmark.WinTop = top;
                top += BookmarkDistance;
            }

            top += BookmarkGroupGap;
        }
    }

    private static void MoveAcross(UIComponent child, SmallBook book)
    {
        Alignment alignment = child.Alignment;
        if (alignment.AlignWidth == AlignWidth.None)
        {
            child.WinLeft += book.SideRoom;
        }

        // A percentage of the wider window has a part of the room in it.
        if (alignment.AlignWidth is AlignWidth.Left or AlignWidth.Both)
        {
            alignment.LeftOffset += book.SideRoom - (2 * book.SideRoom * alignment.LeftOffsetPercent / 100);
        }

        if (alignment.AlignWidth is AlignWidth.Right or AlignWidth.Both)
        {
            alignment.RightOffset += book.SideRoom - (2 * book.SideRoom * alignment.RightOffsetPercent / 100);
        }
    }

    private static void MoveDown(UIComponent child, SmallBook book)
    {
        Alignment alignment = child.Alignment;
        if (alignment.AlignHeight == AlignHeight.None)
        {
            child.WinTop -= book.RowsCutAbove;
        }

        if (alignment.AlignHeight is AlignHeight.Top or AlignHeight.Both)
        {
            alignment.TopOffset -= book.RowsCutAbove;
        }

        if (child is Panel page)
        {
            CutPage(page, ownerCut: book.RowsCutBelow, newHeight: book.Height);
        }
        else if (alignment.AlignHeight is AlignHeight.Bottom or AlignHeight.Both)
        {
            alignment.BottomOffset -= Math.Min(book.RowsCutBelow, RowsBelowCorners);
        }
        else if (child is VerticalScrollBar && alignment.AlignHeight == AlignHeight.None)
        {
            // A bar beside a text ends with it, above the corner of the page.
            child.WinHeight -= book.RowsLostOnPages;
        }
    }

    // Takes the rows from a page, or from a panel on it, that its owner has no more. The controls at its lower edge
    // keep their places as long as there is room below them.
    private static void CutPage(Panel page, int ownerCut, int newHeight)
    {
        Alignment alignment = page.Alignment;
        int cut;
        if (alignment.AlignHeight is AlignHeight.Bottom or AlignHeight.Both)
        {
            int taken = Math.Min(ownerCut, alignment.BottomOffset);
            alignment.BottomOffset -= taken;
            cut = alignment.AlignHeight == AlignHeight.Both ? ownerCut - taken : 0;
        }
        else
        {
            cut = alignment.AlignHeight == AlignHeight.None ? Math.Max(0, page.WinTop + page.WinHeight - newHeight) : 0;
            page.WinHeight -= cut;
        }

        if (cut == 0)
        {
            return;
        }

        foreach (UIComponent child in page.Children)
        {
            if (child is Panel panel)
            {
                CutPage(panel, ownerCut: cut, newHeight: page.WinHeight);
            }
            else if (child.Alignment.AlignHeight is AlignHeight.Bottom or AlignHeight.Both)
            {
                child.Alignment.BottomOffset -= Math.Min(cut, child.Alignment.BottomOffset);
            }
        }
    }

    public override void SetSize()
    {
        if (_smallBook is not null && WindowManagerOrNull is { IsSmallImage: false })
        {
            // The window has taken the places back. The pictures are not on that list.
            _smallBook = null;
            foreach (Button bookmark in _leftBookmarks.Concat(_rightBookmarks).SelectMany(group => group))
            {
                bookmark.ImageLibraryIcon = ImageLibraryFrame;
            }
        }

        base.SetSize();
        if (_smallBook is { } book)
        {
            FrameLeft += book.SideRoom;
            FrameRight -= book.SideRoom;
            FrameTop = Math.Max(0, FrameTop - book.RowsCutAbove);
        }
    }

    // The book keeps the size of its picture. The window cuts it at the upper and the lower edge.
    public override void Draw(LockedSurface lockedSurface)
    {
        if (_smallBook is not { } book || !Visible)
        {
            base.Draw(lockedSurface);
            return;
        }

        (int left, int top, int width, int height) = (WinLeft, WinTop, WinWidth, WinHeight);
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(left, top, left + width, top + height), color: MaskColor, lockedSurface);
        try
        {
            SetWinLeftWithoutInvalidate(left + book.SideRoom);
            SetWinTopWithoutInvalidate(top - book.RowsCutAbove);
            SetWinWidthWithoutInvalidate(width - (2 * book.SideRoom));
            SetWinHeightWithoutInvalidate(book.RowsCutAbove + height + book.RowsCutBelow);
            base.Draw(lockedSurface);
        }
        finally
        {
            SetWinLeftWithoutInvalidate(left);
            SetWinTopWithoutInvalidate(top);
            SetWinWidthWithoutInvalidate(width);
            SetWinHeightWithoutInvalidate(height);
        }
    }
}

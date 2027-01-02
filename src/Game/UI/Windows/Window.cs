// Translated from AoWWindow.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// { The AoWWindow unit of aowInt.dpl: TAOWWindow, the ordinary window of the window manager. It
//   draws its frame and texture, can be dragged by its title area (DragHeight) and resized by its
//   borders, and keeps itself inside the window manager's screen and borders. }
// no fields of its own. It uses the dragging fields of TAOWWindowControl: FDragging (0 none, 1
// dragging, 2 resizing), FDragX and FDragY (the mouse's offset from the edge being moved),
// FResizingX and FResizingY (0 none, 1 the left or top edge, 2 the right or bottom edge)
public partial class Window : GenericWindow
{
    // AoWWindow.pas:54
    public Window(Component? owner) : base(owner) => UseManagerBorders = true;

    // A press on the border this many border sizes from a corner changes the width and the height together.
    private const int CornerBorders = 5;

    /// <summary>The rows at the lower edge that show nothing. A modal window hangs them off a small image.</summary>
    public int EmptyBottomRows { get; set; }

    /// <summary>The larger areas for a finger, of a window with controls that are too small for one.</summary>
    public TouchAreas? TouchAreas { get; set; }

    /// <summary>
    /// The player moved the window or changed its size with the mouse or a finger. Only that gesture raises it. The
    /// program changes the same properties for a layout, a largest size, an alignment or the edge of the image, and a
    /// press without a movement raises <see cref="UIComponent.Changed"/> too.
    /// </summary>
    public event EventHandler? PlacedByPlayer;

    internal void RaisePlacedByPlayer() => PlacedByPlayer?.Invoke(this, e: EventArgs.Empty);

    protected override void ReleaseOwnPress()
    {
        base.ReleaseOwnPress();
        TouchAreas?.Forget();
    }

    // The rows that this window leaves free at the lower edge of the image.
    private int BottomBorder => WindowManager.BottomBorderOf(this);

    public override void Setup()
    {
        bool switched = Visible && FollowImage(WindowManagerOrNull);
        base.Setup();
        if (switched)
        {
            RaiseLayoutSwitched();
        }
    }

    // AoWWindow.pas:63
    // { SetSize: at least as large as the frame corners, between the minimum and maximum size, and
    //   inside the window manager's screen (and borders); the frame rectangle is set for masked
    //   windows }
    public override void SetSize()
    {
        switch (WindowStyle)
        {
            case Style.Normal:
            case Style.Hollow:
                if (ImageLibraryFrame is not null && (ImageLibraryTexture is not null || WindowStyle == Style.Hollow))
                {
                    LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                    LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                    if (frameCorner.Width + frameRight.Width > WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(frameCorner.Width + frameRight.Width);
                    }

                    LibraryImage frameBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomLeft);
                    if (frameCorner.Height + frameBottom.Height > WinHeight && !IsCutOff)
                    {
                        SetWinHeightWithoutInvalidate(frameCorner.Height + frameBottom.Height);
                    }

                    if (MinWidth > 0 && MinWidth > WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(MinWidth);
                    }

                    if (MinHeight > 0 && MinHeight > WinHeight && !IsCutOff)
                    {
                        SetWinHeightWithoutInvalidate(MinHeight);
                    }

                    if (MaxWidth > 0 && MaxWidth < WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(MaxWidth);
                    }

                    if (MaxHeight > 0 && MaxHeight < WinHeight)
                    {
                        SetWinHeightWithoutInvalidate(MaxHeight);
                    }

                    if (WindowManager.WinWidth > 0 && WindowManager.WinHeight > 0)
                    {
                        if (UseManagerBorders)
                        {
                            if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                            {
                                FitLeft(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
                            }

                            if (WindowManager.BorderLeft > WinLeft)
                            {
                                FitLeft(WindowManager.BorderLeft);
                                if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                                {
                                    FitWidth(WindowManager.WinWidth - WindowManager.BorderRight - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                            {
                                FitTop(WindowManager.WinHeight - BottomBorder - WinHeight);
                            }

                            if (WindowManager.BorderTop > WinTop)
                            {
                                FitTop(WindowManager.BorderTop);
                                if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                                {
                                    FitHeight(WindowManager.WinHeight - BottomBorder - WinTop);
                                }
                            }
                        }
                        else
                        {
                            if (WindowManager.WinWidth < WinLeft + WinWidth)
                            {
                                FitLeft(WindowManager.WinWidth - WinWidth);
                            }

                            if (WinLeft < 0)
                            {
                                FitLeft(0);
                                if (WindowManager.WinWidth < WinLeft + WinWidth)
                                {
                                    FitWidth(WindowManager.WinWidth - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight < WinTop + WinHeight)
                            {
                                FitTop(WindowManager.WinHeight - WinHeight);
                            }

                            if (WinTop < 0)
                            {
                                FitTop(0);
                                if (WindowManager.WinHeight < WinTop + WinHeight)
                                {
                                    FitHeight(WindowManager.WinHeight - WinTop);
                                }
                            }
                        }
                    }

                    if (Masked)
                    {
                        if (WindowStyle == Style.Hollow)
                        {
                            FrameLeft = WinWidth;
                            FrameRight = 0;
                            FrameTop = WinHeight;
                            FrameBottom = 0;
                        }
                        else
                        {
                            LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                            LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                            LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                            LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                            FrameLeft = leftEdge.Width;
                            FrameRight = WinWidth - rightEdge.Width;
                            FrameTop = topEdge.Height;
                            FrameBottom = WinHeight - bottomEdge.Height;
                        }
                    }
                }

                break;
            case Style.Borderless:
            case Style.Blank:
                if (ImageLibraryTexture is not null || WindowStyle == Style.Blank)
                {
                    if (MinWidth > 0 && MinWidth > WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(MinWidth);
                    }

                    if (MinHeight > 0 && MinHeight > WinHeight && !IsCutOff)
                    {
                        SetWinHeightWithoutInvalidate(MinHeight);
                    }

                    if (MaxWidth > 0 && MaxWidth < WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(MaxWidth);
                    }

                    if (MaxHeight > 0 && MaxHeight < WinHeight)
                    {
                        SetWinHeightWithoutInvalidate(MaxHeight);
                    }

                    if (WindowManager.WinWidth > 0 && WindowManager.WinHeight > 0)
                    {
                        if (UseManagerBorders)
                        {
                            if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                            {
                                FitLeft(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
                            }

                            if (WindowManager.BorderLeft > WinLeft)
                            {
                                FitLeft(WindowManager.BorderLeft);
                                if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                                {
                                    FitWidth(WindowManager.WinWidth - WindowManager.BorderRight - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                            {
                                FitTop(WindowManager.WinHeight - BottomBorder - WinHeight);
                            }

                            if (WindowManager.BorderTop > WinTop)
                            {
                                FitTop(WindowManager.BorderTop);
                                if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                                {
                                    FitHeight(WindowManager.WinHeight - BottomBorder - WinTop);
                                }
                            }
                        }
                        else
                        {
                            if (WindowManager.WinWidth < WinLeft + WinWidth)
                            {
                                FitLeft(WindowManager.WinWidth - WinWidth);
                            }

                            if (WinLeft < 0)
                            {
                                FitLeft(0);
                                if (WindowManager.WinWidth < WinLeft + WinWidth)
                                {
                                    FitWidth(WindowManager.WinWidth - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight < WinTop + WinHeight)
                            {
                                FitTop(WindowManager.WinHeight - WinHeight);
                            }

                            if (WinTop < 0)
                            {
                                FitTop(0);
                                if (WindowManager.WinHeight < WinTop + WinHeight)
                                {
                                    FitHeight(WindowManager.WinHeight - WinTop);
                                }
                            }
                        }
                    }

                    if (Masked)
                    {
                        FrameLeft = WinWidth;
                        FrameRight = 0;
                        FrameTop = WinHeight;
                        FrameBottom = 0;
                    }
                }

                break;
            default:
                break;
        }

        if (DoubleBuffered && BackSurface is not null)
        {
            _ = BackSurface.Resize(WinWidth, WinHeight);
            if (Masked)
            {
                _ = BackSurface.Clear(MaskColor);
            }
        }

        RaiseInternalResize();

        SurfaceValid = false;
        base.SetSize();
    }

    // AoWWindow.pas:208
    // { ReAlign: a centered window is centered between the window manager's borders }
    public override void ReAlign()
    {
        base.ReAlign();
        if (UseManagerBorders)
        {
            if (Alignment.AlignWidth == AlignWidth.Center)
            {
                // The owner is the window manager.
                SetWinLeftWithoutInvalidate(((OwnerComponent!.WinWidth - WindowManager.BorderLeft - WindowManager.BorderRight) / 2) + WindowManager.BorderLeft - (WinWidth / 2));
            }

            if (Alignment.AlignHeight == AlignHeight.Center)
            {
                // The owner is the window manager.
                SetWinTopWithoutInvalidate(((OwnerComponent!.WinHeight - WindowManager.BorderTop - BottomBorder) / 2) + WindowManager.BorderTop - (WinHeight / 2));
            }
        }
    }

    // AoWWindow.pas:222
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                switch (WindowStyle)
                {
                    case Style.Normal:
                        SizedRectangle filledFrameRectangle = new(WinLeft, WinTop, WinWidth, ContentHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: filledFrameRectangle, ref lockedSurface);
                        LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                        LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                        LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                        LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                        SizedRectangle interiorRectangle = new(WinLeft + leftEdge.Width, WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, ContentHeight - topEdge.Height - bottomEdge.Height);
                        ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: interiorRectangle, ref lockedSurface);
                        break;
                    case Style.Hollow:
                        SizedRectangle frameRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                        ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                        break;
                    case Style.Borderless:
                        SizedRectangle borderlessRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                        ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: borderlessRectangle, ref lockedSurface);
                        break;
                    case Style.Blank:
                    default:
                        break;
                }

                RaiseDrawBack(lockedSurface: lockedSurface);

                SurfaceValid = false;
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Window)))
            {
                throw;
            }
        }
    }

    // AoWWindow.pas:253
    // { CheckMouseDown: a click brings the window to the front; the controls get it first; a left
    //   click in the title area starts dragging, one on a border (Resizable) starts resizing }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        Redraw = false;
        Dragging = 0;
        if (WindowManagerOrNull is not null && !WindowManager.Handled && Visible)
        {
            (x, y) = TouchAreas?.Press(this, x, y) ?? (x, y);
            if (x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                SetPriority(Priority);
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw) && child.Visible && child.CaptureInput && !IsCut(child))
                {
                    child.CheckMouseDown(button, shift, x, y);
                }

                if (child.Handled)
                {
                    child.Redraw = true;
                    Handled = true;
                    Redraw = true;
                }
            }

            if (!Handled && x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                DragX = 0;
                DragY = 0;
                if (button == MouseButton.Left && Draggable && y < WinTop + BorderHeight + DragHeight - 1)
                {
                    Dragging = 1;
                    DragX = x - WinLeft;
                    DragY = y - WinTop;
                }

                if (button == MouseButton.Left && Resizable)
                {
                    ResizingX = 0;
                    ResizingY = 0;
                    if (x < WinLeft + BorderWidth - 1)
                    {
                        Dragging = 2;
                        ResizingX = 1;
                        DragX = x - WinLeft;
                        if (y < (BorderHeight * CornerBorders) + WinTop - 1)
                        {
                            ResizingY = 1;
                            DragY = y - WinTop;
                        }

                        if (y > WinTop + WinHeight - (BorderHeight * CornerBorders))
                        {
                            ResizingY = 2;
                            DragY = WinTop + WinHeight - y;
                        }
                    }

                    if (x > WinLeft + WinWidth - BorderHeight)
                    {
                        Dragging = 2;
                        ResizingX = 2;
                        DragX = WinLeft + WinWidth - x;
                        if (y < (BorderHeight * CornerBorders) + WinTop - 1)
                        {
                            ResizingY = 1;
                            DragY = y - WinTop;
                        }

                        if (y > WinTop + WinHeight - (BorderHeight * CornerBorders))
                        {
                            ResizingY = 2;
                            DragY = WinTop + WinHeight - y;
                        }
                    }

                    if (y < WinTop + BorderHeight - 1)
                    {
                        Dragging = 2;
                        ResizingY = 1;
                        DragY = y - WinTop;
                        if (x < (BorderWidth * CornerBorders) + WinLeft - 1)
                        {
                            ResizingX = 1;
                            DragX = x - WinLeft;
                        }

                        if (x > WinLeft + WinWidth - (BorderWidth * CornerBorders))
                        {
                            ResizingX = 2;
                            DragX = WinLeft + WinWidth - x;
                        }
                    }

                    if (y > WinTop + WinHeight - BorderHeight)
                    {
                        Dragging = 2;
                        ResizingY = 2;
                        DragY = WinTop + WinHeight - y;
                        if (x < (BorderWidth * CornerBorders) + WinLeft - 1)
                        {
                            ResizingX = 1;
                            DragX = x - WinLeft;
                        }

                        if (x > WinLeft + WinWidth - (BorderWidth * CornerBorders))
                        {
                            ResizingX = 2;
                            DragX = WinLeft + WinWidth - x;
                        }
                    }
                }

                Redraw = true;
                Handled = true;
            }

            if (Handled)
            {
                if (WindowManagerOrNull is not null)
                {
                    if (!WindowManager.Handled)
                    {
                        RaiseMouseDown(button, shift, x, y);
                    }
                }
                else
                {
                    RaiseMouseDown(button, shift, x, y);
                }
            }

            if (Modal)
            {
                Handled = true;
            }
        }
    }

    // AoWWindow.pas:376
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        (x, y) = TouchAreas?.Release(x, y) ?? (x, y);
        if (Visible && Valid)
        {
            Dragging = 0;
            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw) && child.Visible && child.CaptureInput && !IsCut(child))
                {
                    child.CheckMouseUp(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            if (x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                Handled = true;
            }

            if (Handled)
            {
                if (!WindowManager.Handled)
                {
                    RaiseMouseUp(button, shift, x, y);
                }
            }
            else
            {
                RaiseMouseUp(button, shift, x, y);
            }

            if (Modal)
            {
                Handled = true;
            }
        }
    }

    // AoWWindow.pas:411
    // { CheckMouseMove drags or resizes the window, passes the move to the controls and sets the
    //   resize cursors over the borders }
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = false;
        OldCursor = Cursor;
        Cursor = WindowCursor;
        InResizeArea = true;
        (x, y) = TouchAreas?.Move(x, y) ?? (x, y);
        if (Visible)
        {
            SizedRectangle before = new(WinLeft, WinTop, WinWidth, WinHeight);
            switch (Dragging)
            {
                case 1:
                    SetWinLeftWithoutInvalidate(x - DragX);
                    SetWinTopWithoutInvalidate(y - DragY);
                    if (WindowManagerOrNull is not null && UseManagerBorders)
                    {
                        if (WindowManager.BorderLeft > WinLeft)
                        {
                            SetWinLeftWithoutInvalidate(WindowManager.BorderLeft);
                        }

                        if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                        {
                            SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
                        }

                        if (WindowManager.BorderTop > WinTop)
                        {
                            SetWinTopWithoutInvalidate(WindowManager.BorderTop);
                        }

                        if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                        {
                            SetWinTopWithoutInvalidate(WindowManager.WinHeight - BottomBorder - WinHeight);
                        }
                    }

                    RaiseChange();

                    if (!DoubleBuffered)
                    {
                        IsDrawn = false;
                    }

                    SurfaceValid = false;
                    break;
                case 2:
                    bool resized = false;
                    switch (ResizingX)
                    {
                        case 1:
                            if (WinLeft + DragX > x)
                            {
                                if (WindowManagerOrNull is not null && UseManagerBorders)
                                {
                                    if (WindowManager.BorderLeft > x - DragX)
                                    {
                                        x = WindowManager.BorderLeft + DragX;
                                    }
                                }
                            }

                            int right = WinLeft + WinWidth;
                            SetWinWidthWithoutInvalidate(WinWidth - x + WinLeft + DragX);
                            if (WinWidth < MinWidth)
                            {
                                SetWinWidthWithoutInvalidate(MinWidth);
                            }

                            if (MaxWidth < WinWidth && MaxWidth > 0)
                            {
                                SetWinWidthWithoutInvalidate(MaxWidth);
                            }

                            SetWinLeftWithoutInvalidate(right - WinWidth);
                            resized = true;
                            break;
                        case 2:
                            SetWinWidthWithoutInvalidate(x + DragX - WinLeft);
                            if (WindowManagerOrNull is not null && UseManagerBorders)
                            {
                                if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                                {
                                    SetWinWidthWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinLeft);
                                }
                            }

                            if (MinWidth > WinWidth)
                            {
                                SetWinWidthWithoutInvalidate(MinWidth);
                            }

                            if (MaxWidth < WinWidth && MaxWidth > 0)
                            {
                                SetWinWidthWithoutInvalidate(MaxWidth);
                            }

                            resized = true;
                            break;
                        default:
                            break;
                    }

                    switch (ResizingY)
                    {
                        case 1:
                            if (WinTop + DragY > y)
                            {
                                if (WindowManagerOrNull is not null && UseManagerBorders)
                                {
                                    if (WindowManager.BorderTop > y - DragY)
                                    {
                                        y = WindowManager.BorderTop + DragY;
                                    }
                                }
                            }

                            int bottom = WinTop + WinHeight;
                            SetWinHeightWithoutInvalidate(WinHeight - y + WinTop + DragY);
                            if (WinHeight < MinHeight)
                            {
                                SetWinHeightWithoutInvalidate(MinHeight);
                            }

                            if (MaxHeight < WinHeight && MaxHeight > 0)
                            {
                                SetWinHeightWithoutInvalidate(MaxHeight);
                            }

                            SetWinTopWithoutInvalidate(bottom - WinHeight);
                            resized = true;
                            break;
                        case 2:
                            SetWinHeightWithoutInvalidate(y + DragY - WinTop);
                            if (WindowManagerOrNull is not null && UseManagerBorders)
                            {
                                if (WindowManager.WinHeight - BottomBorder < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - BottomBorder - WinTop);
                                }
                            }

                            if (MinHeight > WinHeight)
                            {
                                SetWinHeightWithoutInvalidate(MinHeight);
                            }

                            if (MaxHeight < WinHeight && MaxHeight > 0)
                            {
                                SetWinHeightWithoutInvalidate(MaxHeight);
                            }

                            resized = true;
                            break;
                        default:
                            break;
                    }

                    if (resized)
                    {
                        RaiseResize();

                        Aligned = false;
                    }

                    break;
                default:
                    break;
            }

            if (Dragging != 0 && before != new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight))
            {
                RaisePlacedByPlayer();
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw || child.ToolTipCount > 0) && child.Visible && child.CaptureInput && !IsCut(child))
                {
                    child.CheckMouseMove(shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            if (!Handled && x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                Handled = true;
                if (Resizable)
                {
                    if (x < WinLeft + BorderWidth - 1)
                    {
                        Cursor = -9;
                        if (y < (BorderHeight * CornerBorders) + WinTop - 1)
                        {
                            Cursor = -8;
                        }

                        if (y > WinTop + WinHeight - (BorderHeight * CornerBorders))
                        {
                            Cursor = -6;
                        }
                    }
                    else
                    {
                        if (x > WinLeft + WinWidth - BorderWidth)
                        {
                            Cursor = -9;
                            if (y < (BorderHeight * CornerBorders) + WinTop - 1)
                            {
                                Cursor = -6;
                            }

                            if (y > WinTop + WinHeight - (BorderHeight * CornerBorders))
                            {
                                Cursor = -8;
                            }
                        }
                        else
                        {
                            if (y < WinTop + BorderHeight - 1)
                            {
                                Cursor = -7;
                                if (x < (BorderWidth * CornerBorders) + WinLeft - 1)
                                {
                                    Cursor = -8;
                                }

                                if (x > WinLeft + WinWidth - (BorderWidth * CornerBorders))
                                {
                                    Cursor = -6;
                                }
                            }
                            else
                            {
                                if (y > WinTop + WinHeight - BorderHeight)
                                {
                                    Cursor = -7;
                                    if (x < (BorderWidth * CornerBorders) + WinLeft - 1)
                                    {
                                        Cursor = -6;
                                    }

                                    if (x > WinLeft + WinWidth - (BorderWidth * CornerBorders))
                                    {
                                        Cursor = -8;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (Handled)
            {
                if (WindowManagerOrNull is not null)
                {
                    if (!WindowManager.Handled)
                    {
                        RaiseMouseMove(shift, x, y);
                    }
                }
                else
                {
                    RaiseMouseMove(shift, x, y);
                }
            }

            if (Modal)
            {
                Handled = true;
            }
        }

        if (Cursor != OldCursor)
        {
            RaiseChangeCursor();
        }
    }
}

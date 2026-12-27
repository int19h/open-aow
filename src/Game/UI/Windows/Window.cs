// Translated from AoWWindow.pas.
using System.Diagnostics.CodeAnalysis;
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

    // The height of the first layout, before a short screen clamps the window (issue 735).
    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and an auto property changes the recorded name.")]
    private int _laidOutHeight;

    internal int LaidOutHeight => _laidOutHeight;

    private void RememberLaidOutHeight()
    {
        if (_laidOutHeight == 0 && WinHeight > 0)
        {
            _laidOutHeight = WinHeight;
        }
    }

    // AoWWindow.pas:63
    // { SetSize: at least as large as the frame corners, between the minimum and maximum size, and
    //   inside the window manager's screen (and borders); the frame rectangle is set for masked
    //   windows }
    public override void SetSize()
    {
        // The height before the screen clamp. A later SetSize keeps the first one.
        RememberLaidOutHeight();
        switch (WindowStyle)
        {
            case Style.Normal:
            case Style.Hollow:
                if (ImageLibraryFrame is not null && (ImageLibraryTexture is not null || WindowStyle == Style.Hollow))
                {
                    LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                    LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 2);
                    if (frameCorner.Width + frameRight.Width > WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(frameCorner.Width + frameRight.Width);
                    }

                    LibraryImage frameBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 5);
                    if (frameCorner.Height + frameBottom.Height > WinHeight)
                    {
                        SetWinHeightWithoutInvalidate(frameCorner.Height + frameBottom.Height);
                    }

                    if (MinWidth > 0 && MinWidth > WinWidth)
                    {
                        SetWinWidthWithoutInvalidate(MinWidth);
                    }

                    if (MinHeight > 0 && MinHeight > WinHeight)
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
                                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
                            }

                            if (WindowManager.BorderLeft > WinLeft)
                            {
                                SetWinLeftWithoutInvalidate(WindowManager.BorderLeft);
                                if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                                {
                                    SetWinWidthWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinHeight);
                            }

                            if (WindowManager.BorderTop > WinTop)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.BorderTop);
                                if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinTop);
                                }
                            }
                        }
                        else
                        {
                            if (WindowManager.WinWidth < WinLeft + WinWidth)
                            {
                                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WinWidth);
                            }

                            if (WinLeft < 0)
                            {
                                SetWinLeftWithoutInvalidate(0);
                                if (WindowManager.WinWidth < WinLeft + WinWidth)
                                {
                                    SetWinWidthWithoutInvalidate(WindowManager.WinWidth - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight < WinTop + WinHeight)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.WinHeight - WinHeight);
                            }

                            if (WinTop < 0)
                            {
                                SetWinTopWithoutInvalidate(0);
                                if (WindowManager.WinHeight < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - WinTop);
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
                            LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 3);
                            LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 4);
                            LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 1);
                            LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 6);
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

                    if (MinHeight > 0 && MinHeight > WinHeight)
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
                                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
                            }

                            if (WindowManager.BorderLeft > WinLeft)
                            {
                                SetWinLeftWithoutInvalidate(WindowManager.BorderLeft);
                                if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
                                {
                                    SetWinWidthWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinHeight);
                            }

                            if (WindowManager.BorderTop > WinTop)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.BorderTop);
                                if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinTop);
                                }
                            }
                        }
                        else
                        {
                            if (WindowManager.WinWidth < WinLeft + WinWidth)
                            {
                                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WinWidth);
                            }

                            if (WinLeft < 0)
                            {
                                SetWinLeftWithoutInvalidate(0);
                                if (WindowManager.WinWidth < WinLeft + WinWidth)
                                {
                                    SetWinWidthWithoutInvalidate(WindowManager.WinWidth - WinLeft);
                                }
                            }

                            if (WindowManager.WinHeight < WinTop + WinHeight)
                            {
                                SetWinTopWithoutInvalidate(WindowManager.WinHeight - WinHeight);
                            }

                            if (WinTop < 0)
                            {
                                SetWinTopWithoutInvalidate(0);
                                if (WindowManager.WinHeight < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - WinTop);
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
                SetWinTopWithoutInvalidate(((OwnerComponent!.WinHeight - WindowManager.BorderTop - WindowManager.BorderBottom) / 2) + WindowManager.BorderTop - (WinHeight / 2));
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
                        SizedRectangle rectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: rectangle, ref lockedSurface);
                        LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 1);
                        LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 6);
                        LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 3);
                        LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 4);
                        SizedRectangle interiorRectangle = new(WinLeft + leftEdge.Width, WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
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
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int X, int Y)
    {
        Handled = false;
        Redraw = false;
        Dragging = 0;
        if (WindowManagerOrNull is not null && !WindowManager.Handled && Visible)
        {
            if (X > WinLeft - 1 && X < WinLeft + WinWidth && Y > WinTop - 1 && Y < WinTop + WinHeight)
            {
                SetPriority(Priority);
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent child = Children[i]!;
                // No slot of the child list is empty.
                child.Handled = false;
                if (ReachesChild(child, childIndex: i, X, Y, countToolTip: false))
                {
                    child.CheckMouseDown(button, shift, X, Y);
                }

                if (child.Handled)
                {
                    child.Redraw = true;
                    Handled = true;
                    Redraw = true;
                }
            }

            if (!Handled && X > WinLeft - 1 && X < WinLeft + WinWidth && Y > WinTop - 1 && Y < WinTop + WinHeight)
            {
                DragX = 0;
                DragY = 0;
                if (button == MouseButton.Left && Draggable && Y < WinTop + BorderHeight + DragHeight - 1)
                {
                    Dragging = 1;
                    DragX = X - WinLeft;
                    DragY = Y - WinTop;
                }

                if (button == MouseButton.Left && Resizable)
                {
                    ResizingX = 0;
                    ResizingY = 0;
                    if (X < WinLeft + BorderWidth - 1)
                    {
                        Dragging = 2;
                        ResizingX = 1;
                        DragX = X - WinLeft;
                        if (Y < (BorderHeight * 5) + WinTop - 1)
                        {
                            ResizingY = 1;
                            DragY = Y - WinTop;
                        }

                        if (Y > WinTop + WinHeight - (BorderHeight * 5))
                        {
                            ResizingY = 2;
                            DragY = WinTop + WinHeight - Y;
                        }
                    }

                    if (X > WinLeft + WinWidth - BorderHeight)
                    {
                        Dragging = 2;
                        ResizingX = 2;
                        DragX = WinLeft + WinWidth - X;
                        if (Y < (BorderHeight * 5) + WinTop - 1)
                        {
                            ResizingY = 1;
                            DragY = Y - WinTop;
                        }

                        if (Y > WinTop + WinHeight - (BorderHeight * 5))
                        {
                            ResizingY = 2;
                            DragY = WinTop + WinHeight - Y;
                        }
                    }

                    if (Y < WinTop + BorderHeight - 1)
                    {
                        Dragging = 2;
                        ResizingY = 1;
                        DragY = Y - WinTop;
                        if (X < (BorderWidth * 5) + WinLeft - 1)
                        {
                            ResizingX = 1;
                            DragX = X - WinLeft;
                        }

                        if (X > WinLeft + WinWidth - (BorderWidth * 5))
                        {
                            ResizingX = 2;
                            DragX = WinLeft + WinWidth - X;
                        }
                    }

                    if (Y > WinTop + WinHeight - BorderHeight)
                    {
                        Dragging = 2;
                        ResizingY = 2;
                        DragY = WinTop + WinHeight - Y;
                        if (X < (BorderWidth * 5) + WinLeft - 1)
                        {
                            ResizingX = 1;
                            DragX = X - WinLeft;
                        }

                        if (X > WinLeft + WinWidth - (BorderWidth * 5))
                        {
                            ResizingX = 2;
                            DragX = WinLeft + WinWidth - X;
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
                        RaiseMouseDown(button, shift, X, Y);
                    }
                }
                else
                {
                    RaiseMouseDown(button, shift, X, Y);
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
        if (Visible && Valid)
        {
            Dragging = 0;
            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent child = Children[i]!;
                // No slot of the child list is empty.
                child.Handled = false;
                if (ReachesChild(child, childIndex: i, x, y, countToolTip: false))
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
        if (Visible)
        {
            int i;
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

                        if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                        {
                            SetWinTopWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinHeight);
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

                            i = WinLeft + WinWidth;
                            SetWinWidthWithoutInvalidate(WinWidth - x + WinLeft + DragX);
                            if (WinWidth < MinWidth)
                            {
                                SetWinWidthWithoutInvalidate(MinWidth);
                            }

                            if (MaxWidth < WinWidth && MaxWidth > 0)
                            {
                                SetWinWidthWithoutInvalidate(MaxWidth);
                            }

                            SetWinLeftWithoutInvalidate(i - WinWidth);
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

                            i = WinTop + WinHeight;
                            SetWinHeightWithoutInvalidate(WinHeight - y + WinTop + DragY);
                            if (WinHeight < MinHeight)
                            {
                                SetWinHeightWithoutInvalidate(MinHeight);
                            }

                            if (MaxHeight < WinHeight && MaxHeight > 0)
                            {
                                SetWinHeightWithoutInvalidate(MaxHeight);
                            }

                            SetWinTopWithoutInvalidate(i - WinHeight);
                            resized = true;
                            break;
                        case 2:
                            SetWinHeightWithoutInvalidate(y + DragY - WinTop);
                            if (WindowManagerOrNull is not null && UseManagerBorders)
                            {
                                if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
                                {
                                    SetWinHeightWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinTop);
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

            i = Children.Count - 1;
            for (; i >= 0; i -= 1)
            {
                UIComponent child = Children[i]!;
                // No slot of the child list is empty.
                child.Handled = false;
                if (ReachesChild(child, childIndex: i, x, y, countToolTip: true))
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
                        if (y < (BorderHeight * 5) + WinTop - 1)
                        {
                            Cursor = -8;
                        }

                        if (y > WinTop + WinHeight - (BorderHeight * 5))
                        {
                            Cursor = -6;
                        }
                    }
                    else
                    {
                        if (x > WinLeft + WinWidth - BorderWidth)
                        {
                            Cursor = -9;
                            if (y < (BorderHeight * 5) + WinTop - 1)
                            {
                                Cursor = -6;
                            }

                            if (y > WinTop + WinHeight - (BorderHeight * 5))
                            {
                                Cursor = -8;
                            }
                        }
                        else
                        {
                            if (y < WinTop + BorderHeight - 1)
                            {
                                Cursor = -7;
                                if (x < (BorderWidth * 5) + WinLeft - 1)
                                {
                                    Cursor = -8;
                                }

                                if (x > WinLeft + WinWidth - (BorderWidth * 5))
                                {
                                    Cursor = -6;
                                }
                            }
                            else
                            {
                                if (y > WinTop + WinHeight - BorderHeight)
                                {
                                    Cursor = -7;
                                    if (x < (BorderWidth * 5) + WinLeft - 1)
                                    {
                                        Cursor = -6;
                                    }

                                    if (x > WinLeft + WinWidth - (BorderWidth * 5))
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

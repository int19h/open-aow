// Translated from StartMenu.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// whole-menu image library
public sealed class StartMenu(Component? owner) : Menu(owner)
{
    // The height with the whole frame, whatever the count of the items is.
    private const int FullHeight = 377;

    // The menu ends this far above the lower edge of the image.
    private const int RowsBelowMenu = 16;

    // StartMenu.pas:30
    public override void SetSize()
    {
        base.SetSize();
        SetWinHeightWithoutInvalidate(FullHeight);
        WindowManager? windowManager = WindowManager;
        if (windowManager is not null && OwnerMenuBar is not null)
        {
            SetWinTopWithoutInvalidate(windowManager.WinHeight - (FullHeight + RowsBelowMenu));
        }

        SetWinLeftWithoutInvalidate(0);
    }

    // StartMenu.pas:41
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            SetVisibleWithoutUpdate(isVisible);
            if (Visible)
            {
                Highlighted = -1;
                SetWinHeightWithoutInvalidate(FullHeight);
                WindowManager? windowManager = WindowManager;
                if (windowManager is not null && OwnerMenuBar is not null)
                {
                    SetWinTopWithoutInvalidate(windowManager.WinHeight - (FullHeight + RowsBelowMenu));
                }

                SetWinLeftWithoutInvalidate(0);
                IsDrawn = false;
                if (!IsHidden)
                {
                    BackRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
                }

                RaiseShow();
            }
            else
            {
                MenuBar? menuBar = OwnerMenuBar;
                if (menuBar is not null)
                {
                    menuBar.Selected = -1;
                    menuBar.IsDrawn = false;
                }

                IsHidden = true;
                RaiseHide();
            }
        }

        if (Visible)
        {
            if (!Valid || !Aligned || !Sized)
            {
                Setup();
            }

            ClearBlitList();
            ClearDrawList();
            IsDrawn = false;
            SetPriority(Priority);
        }
    }

    // StartMenu.pas:87
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                if (!IsDrawn)
                {
                    Rect oldClip = lockedSurface.ClipRectangle;
                    Font.Color = Color;
                    ImageDraw.Required(ImageLibraryWholeMenu, index: Highlighted + 1).ShowClipped(0, 0, lockedSurface);
                    for (int itemIndex = 0, last = Items.Count - 1; itemIndex <= last; itemIndex++)
                    {
                        if (Items.Count > 0)
                        {
                            LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                            if (WinLeft + WinWidth - frameRight.Width < oldClip.Right)
                            {
                                Rect clipRectangle = lockedSurface.ClipRectangle;
                                clipRectangle.Right = WinLeft + WinWidth - frameRight.Width;
                                lockedSurface.ClipRectangle = clipRectangle;
                            }

                            if (itemIndex == Highlighted)
                            {
                                Font.Color = SelectedColor;
                            }

                            string itemText = Items[itemIndex];
                            LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                            LibraryImage frameLeft = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                            Font.SetText(WinLeft + BorderWidth + frameLeft.Width, WinTop + BorderHeight + frameCorner.Height + (ItemHeight * itemIndex), text: itemText, lockedSurface);
                            if (itemIndex == Highlighted)
                            {
                                Font.Color = Color;
                            }

                            int drawItem = itemIndex;
                            LibraryImage frameTop = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                            Rect drawItemRectangle = new(WinLeft + frameLeft.Width, WinTop + frameTop.Height + (ItemHeight * itemIndex), WinLeft + WinWidth, WinTop + frameTop.Height + ((itemIndex + 1) * ItemHeight));
                            lockedSurface = RaiseDrawItem(drawRectangle: drawItemRectangle, drawItem: drawItem, lockedSurface: lockedSurface);

                            lockedSurface.ClipRectangle = oldClip;
                        }
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(StartMenu)))
            {
                throw;
            }
        }
    }

    // StartMenu.pas:123
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (Valid)
        {
            LibraryImage frameBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
            SetWinHeightWithoutInvalidate(WinHeight - frameBottom.Height);
            base.CheckMouseDown(button, shift, x, y);
            SetWinHeightWithoutInvalidate(WinHeight + frameBottom.Height);
        }
    }

    [Published]
    public ImageLibrary? ImageLibraryWholeMenu { get; set; }
}

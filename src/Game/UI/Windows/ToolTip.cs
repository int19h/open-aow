// Translated from AOWToolTip.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.UI.Windows;

// { The ToolTip unit of aowInt.dpl: TAOWToolTip, the small window that TAOWControl shows with a
//   control's tool tip text after the mouse rested on it for ToolTipDelay updates. }
// Fields: _items, OnDrawItem, _toolTipStatic, _toolTipDelay, _showDuration, _itemHeight,
// FShowing, FControlRect (the control on the screen. the tip shows at its bottom right),
// FItemIndex, FItemRect (the line being drawn, for OnDrawItem), FLines (Items broken into lines
// that fit)
public sealed class ToolTip : GenericWindow
{
    [Published]
    public event EventHandler? ItemDrawn;

    public Rect ControlRectangle { get; set; }

    private readonly DelphiStringList _lines;

    // AOWToolTip.pas:62
    public ToolTip(Component owner) : base(owner)
    {
        _lines = [];
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        ShowDuration = 100;
        ItemHeight = DefaultLineHeight;
    }

    // AOWToolTip.pas:79
    public override void Validate()
    {
        if (ImageLibraryFrame is not null)
        {
            ImageLibraryFrame = ImageLibraryFrame.CheckImageLibrary(ImageLibraryIndexFrame, count: 8, sender: this);
        }

        if (ImageLibraryTexture is not null)
        {
            ImageLibraryTexture = ImageLibraryTexture.CheckImageLibrary(ImageLibraryIndexTexture, count: 1, sender: this);
        }

        if (OwnerComponent is not null && ImageLibraryFrame is not null && ImageLibraryTexture is not null && FontOrNull is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AOWToolTip.pas:95
    // { SetSize breaks the lines of Items into FLines so that each fits the width (moving the last
    //   characters of a line to the next one up to a space), sizes the tool tip to the text and keeps
    //   it on the screen. The width limit of the line breaking uses the images 3 and 4 of the frame
    //   library instead of FILIndexFrame + 3 and + 4, and the minimum width adds the width of the
    //   top left corner twice (original bugs). }
    public override void SetSize()
    {
        if (OwnerItem != 0)
        {
            SetWinWidthWithoutInvalidate(OwnerItem);
        }
        else
        {
            OwnerItem = WinWidth;
        }

        LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
        LibraryImage frameBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomLeft);
        if (frameCorner.Height + frameBottom.Height > WinHeight)
        {
            SetWinHeightWithoutInvalidate(frameCorner.Height + frameBottom.Height);
        }

        LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
        if (frameCorner.Width + frameRight.Width > WinWidth)
        {
            SetWinWidthWithoutInvalidate(frameCorner.Width + frameCorner.Width);
        }

        _lines.Clear();
        int lineIndex = 0;
        int last = Items.Count - 1;
        for (; lineIndex <= last; lineIndex += 1)
        {
            string itemText = Items[lineIndex];
            _ = _lines.Add(itemText);
        }

        if (_lines.Count > 0)
        {
            lineIndex = 0;
            while (lineIndex < _lines.Count)
            {
                bool moved = false;
                bool done = true;
                while (true)
                {
                    bool notDone = !done;
                    if (!notDone)
                    {
                        string line = _lines[lineIndex];
                        int textWidth = Font.GetTextWidth(line);
                        LibraryImage frameLeft = ImageDraw.Required(ImageLibraryFrame, index: 3);
                        LibraryImage frameRightEdge = ImageDraw.Required(ImageLibraryFrame, index: 4);
                        notDone = textWidth > WinWidth - frameLeft.Width - frameRightEdge.Width - (BorderWidth * 2);
                    }

                    if (!(notDone && _lines[lineIndex].Length > 1))
                    {
                        break;
                    }

                    done = false;
                    if (lineIndex < _lines.Count - 1)
                    {
                        if (moved)
                        {
                            string lineForLength = _lines[lineIndex];
                            string line = _lines[lineIndex];
                            string nextLine = _lines[lineIndex + 1];
                            _lines[lineIndex + 1] = Copy(line, index: lineForLength.Length, count: 1) + nextLine;
                        }
                        else
                        {
                            string lineForLength = _lines[lineIndex];
                            string line = _lines[lineIndex];
                            _lines.Insert(lineIndex + 1, value: Copy(line, index: lineForLength.Length, count: 1));
                        }
                    }
                    else
                    {
                        string lineForLength = _lines[lineIndex];
                        string line = _lines[lineIndex];
                        _ = _lines.Add(Copy(line, index: lineForLength.Length, count: 1));
                    }

                    string lineToTrim = _lines[lineIndex];
                    _lines[lineIndex] = Copy(lineToTrim, index: 1, count: lineToTrim.Length - 1);
                    moved = true;
                    string lineForSpace = _lines[lineIndex];
                    if (Copy(_lines[lineIndex], index: lineForSpace.Length, count: 1) == " ")
                    {
                        done = true;
                    }
                }

                lineIndex += 1;
            }

            LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
            LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
            int count = _lines.Count;
            SetWinHeightWithoutInvalidate(topEdge.Height + bottomEdge.Height + (BorderHeight * 2) + (count * ItemHeight));
            string firstLine = _lines[0];
            int firstLineWidth = Font.GetTextWidth(firstLine);
            LibraryImage leftCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
            LibraryImage rightCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
            if (firstLineWidth < WinWidth - leftCorner.Width - rightCorner.Width - (BorderWidth * 2))
            {
                SetWinWidthWithoutInvalidate(firstLineWidth + leftCorner.Width + rightCorner.Width + (BorderWidth * 2));
            }
        }

        if (Masked)
        {
            LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
            LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
            LibraryImage maskTop = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
            LibraryImage maskBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
            FrameLeft = leftEdge.Width;
            FrameRight = WinWidth - rightEdge.Width;
            FrameTop = maskTop.Height;
            FrameBottom = WinHeight - maskBottom.Height;
        }

        SetWinLeftWithoutInvalidate(ControlRectangle.Right);
        SetWinTopWithoutInvalidate(ControlRectangle.Bottom);
        if (WindowManager.WinWidth < WinLeft + WinWidth)
        {
            SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WinWidth);
        }

        if (WinTop + WinHeight > WindowManager.WinHeight)
        {
            SetWinTopWithoutInvalidate(ControlRectangle.Top - WinHeight);
        }

        if (WinTop < 0)
        {
            SetWinTopWithoutInvalidate(0);
        }

        base.SetSize();
    }

    // AOWToolTip.pas:162
    public override void Update()
    {
        bool doubleBuffered = DoubleBuffered;
        DoubleBuffered = false;
        base.Update();
        DoubleBuffered = doubleBuffered;
    }

    // AOWToolTip.pas:186
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            SetVisibleWithoutUpdate(isVisible);
            if (!Visible)
            {
                IsHidden = true;
                RaiseHide();
            }
            else
            {
                if (DoubleBuffered)
                {
                    SurfaceValid = false;
                }
                else
                {
                    IsDrawn = false;
                }

                if (!IsHidden)
                {
                    BackRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
                }

                RaiseShow();
            }

            if (Visible)
            {
                IsHidden = false;
                SetPriority(Priority);
            }
        }

        BackRectangle = BackRectangle with { Width = 0, Height = 0 };
    }

    // AOWToolTip.pas:223
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                SizedRectangle frameRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                // Validate accepts the control, and picks its style, by the libraries that it has.
                ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                SizedRectangle interiorRectangle = new(WinLeft + leftEdge.Width, WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
                ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: interiorRectangle, ref lockedSurface);
                Font.Color = Color;
                Rect oldClip = lockedSurface.ClipRectangle;
                if (_lines.Count > 0)
                {
                    LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                    for (int lineIndex = 0, last = _lines.Count - 1; lineIndex <= last; lineIndex++)
                    {
                        if (WinLeft + WinWidth - rightEdge.Width < oldClip.Right)
                        {
                            Rect clipRectangle = lockedSurface.ClipRectangle;
                            clipRectangle.Right = WinLeft + WinWidth - rightEdge.Width;
                            lockedSurface.ClipRectangle = clipRectangle;
                        }

                        if (lineIndex < _lines.Count && _lines.Count > 0)
                        {
                            string line = _lines[lineIndex];
                            Font.SetText(WinLeft + BorderWidth + leftEdge.Width, WinTop + BorderHeight + frameCorner.Height + (ItemHeight * lineIndex), text: line, lockedSurface);
                            ItemDrawn?.Invoke(this, e: EventArgs.Empty);
                        }

                        lockedSurface.ClipRectangle = oldClip;
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(ToolTip)))
            {
                throw;
            }
        }
    }

    // AOWToolTip.pas:266
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y) => SetVisible(false);

    // AOWToolTip.pas:172
    public void SetItems(DelphiStringList items)
    {
        _lines.Clear();
        Items.Clear();
        for (int i = 0, last = items.Count - 1; i <= last; i++)
        {
            string lineText = items[i];
            _ = _lines.Add(lineText);
            string itemText = items[i];
            _ = Items.Add(itemText);
        }

        Sized = false;
    }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public bool ToolTipStatic { get; set; }

    [Published]
    public int ToolTipDelay { get; set; }

    [Published]
    public int ShowDuration { get; set; }

    [Published]
    public int ItemHeight { get; set; }
}

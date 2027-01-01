// Translated from AoWFrame.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: _frameType, _imageLibraryFrame, _imageLibraryTexture, _imageLibraryLine, _imageLibraryIndexFrame, _imageLibraryIndexLine,
// _imageLibraryIndexTexture, _popupMenu
public sealed class Frame(Component? owner) : Control(owner)
{
    private InterfaceImageLibrary? _imageLibraryFrame;
    private InterfaceImageLibrary? _imageLibraryTexture;
    private InterfaceImageLibrary? _imageLibraryLine;
    private int _imageLibraryIndexFrame;
    private int _imageLibraryIndexLine;
    private int _imageLibraryIndexTexture;

    // AoWFrame.pas:63
    public override void Validate()
    {
        if (_imageLibraryFrame is not null)
        {
            _imageLibraryFrame = _imageLibraryFrame.CheckImageLibrary(_imageLibraryIndexFrame, count: 8, sender: this);
        }

        if (_imageLibraryTexture is not null)
        {
            _imageLibraryTexture = _imageLibraryTexture.CheckImageLibrary(_imageLibraryIndexTexture, count: 1, sender: this);
        }

        if (_imageLibraryLine is not null)
        {
            _imageLibraryLine = _imageLibraryLine.CheckImageLibrary(_imageLibraryIndexLine, count: 3, sender: this);
        }

        if (_imageLibraryFrame is not null || _imageLibraryLine is not null)
        {
            Valid = true;
            if (_imageLibraryFrame is not null)
            {
                FrameType = _imageLibraryTexture is not null ? FrameType.FilledBox : FrameType.HollowBox;
            }
            else
            {
                if (_imageLibraryLine is not null)
                {
                    if (FrameType != FrameType.HorizontalLine)
                    {
                        FrameType = FrameType.VertLine;
                    }
                }
            }
        }

        base.Validate();
    }

    // AoWFrame.pas:113
    public override void SetSize()
    {
        switch (FrameType)
        {
            case FrameType.FilledBox:
            case FrameType.HollowBox:
                LibraryImage frameTop = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame);
                LibraryImage frameBottom = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.BottomLeft);
                if (frameTop.Height + frameBottom.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(frameTop.Height + frameBottom.Height);
                }

                LibraryImage frameRight = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopRight);
                if (frameTop.Width + frameRight.Width > WinWidth)
                {
                    SetWinWidthWithoutInvalidate(frameTop.Width + frameRight.Width);
                }

                break;
            case FrameType.HorizontalLine:
                LibraryImage lineLeft = ImageDraw.Required(_imageLibraryLine, index: _imageLibraryIndexLine);
                LibraryImage lineRight = ImageDraw.Required(_imageLibraryLine, index: _imageLibraryIndexLine + 2);
                SetWinHeightWithoutInvalidate(lineLeft.Height);
                if (lineLeft.Width + lineRight.Width > WinWidth)
                {
                    SetWinWidthWithoutInvalidate(lineLeft.Width + lineRight.Width);
                }

                break;
            case FrameType.VertLine:
                LibraryImage lineTop = ImageDraw.Required(_imageLibraryLine, index: _imageLibraryIndexLine);
                LibraryImage lineBottom = ImageDraw.Required(_imageLibraryLine, index: _imageLibraryIndexLine + 2);
                if (lineTop.Height + lineBottom.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(lineTop.Height + lineBottom.Height);
                }

                SetWinWidthWithoutInvalidate(lineTop.Width);
                break;
            default:
                break;
        }

        base.SetSize();
    }

    // AoWFrame.pas:166
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                switch (FrameType)
                {
                    case FrameType.VertLine:
                        SizedRectangle verticalLineRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryLine!.DrawVerticalStrip(_imageLibraryIndexLine, area: verticalLineRectangle, ref lockedSurface);
                        break;
                    case FrameType.HorizontalLine:
                        SizedRectangle horizontalLineRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        _imageLibraryLine!.DrawHorizontalStrip(_imageLibraryIndexLine, area: horizontalLineRectangle, ref lockedSurface);
                        break;
                    case FrameType.HollowBox:
                        SizedRectangle frameRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        _imageLibraryFrame!.DrawFrame(_imageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                        break;
                    case FrameType.FilledBox:
                        SizedRectangle filledFrameRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        _imageLibraryFrame!.DrawFrame(_imageLibraryIndexFrame, area: filledFrameRectangle, ref lockedSurface);
                        LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopEdge);
                        LibraryImage bottomEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.BottomEdge);
                        LibraryImage leftEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.LeftEdge);
                        LibraryImage rightEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.RightEdge);
                        SizedRectangle interiorRectangle = new(Window.AbsoluteLeft + WinLeft + leftEdge.Width, Window.AbsoluteTop + WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
                        _imageLibraryTexture!.DrawTiled(_imageLibraryIndexTexture, area: interiorRectangle, ref lockedSurface);
                        break;
                    default:
                        break;
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Frame)))
            {
                throw;
            }
        }
    }

    // AoWFrame.pas:202
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseDown(button, shift, x, y);

            if (button == MouseButton.Right && PopupMenu is not null)
            {
                PopupMenu.SetPopupOwner(this);
                PopupMenu.WinLeft = x;
                PopupMenu.WinTop = y;
                if (PopupMenu.WindowManagerOrNull is not null)
                {
                    if (PopupMenu.IsHidden)
                    {
                        if (PopupMenu.MenuLeft + PopupMenu.WinWidth > PopupMenu.WindowManager.WinWidth)
                        {
                            PopupMenu.WinLeft = x - PopupMenu.WinWidth;
                        }

                        if (PopupMenu.MenuTop + PopupMenu.WinHeight > PopupMenu.WindowManager.WinHeight)
                        {
                            PopupMenu.WinTop = y - PopupMenu.WinHeight;
                        }
                    }
                    else
                    {
                        if (PopupMenu.WinLeft + PopupMenu.WinWidth > PopupMenu.WindowManager.WinWidth)
                        {
                            PopupMenu.WinLeft = x - PopupMenu.WinWidth;
                        }

                        if (PopupMenu.WinTop + PopupMenu.WinHeight > PopupMenu.WindowManager.WinHeight)
                        {
                            PopupMenu.WinTop = y - PopupMenu.WinHeight;
                        }
                    }
                }

                PopupMenu.Visible = true;
            }
        }
    }

    // AoWFrame.pas:237
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWFrame.pas:246
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            RaiseMouseMove(shift, x, y);
        }
    }

    // AoWFrame.pas:255
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWFrame.pas:86
    public void SetImageLibraryIndexFrame(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexFrame)
        {
            _imageLibraryIndexFrame = imageIndex;
            Valid = false;
        }
    }

    // AoWFrame.pas:95
    public void SetImageLibraryIndexLine(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexLine)
        {
            _imageLibraryIndexLine = imageIndex;
            Valid = false;
        }
    }

    // AoWFrame.pas:104
    public void SetImageLibraryIndexTexture(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTexture)
        {
            _imageLibraryIndexTexture = imageIndex;
            Valid = false;
        }
    }

    [Published]
    public FrameType FrameType { get; set; }

    [Published]
    public InterfaceImageLibrary? ImageLibraryFrame
    {
        get => _imageLibraryFrame;
        set
        {
            if (value != _imageLibraryFrame)
            {
                Valid = false;
                _imageLibraryFrame = value;
            }
        }
    }

    [Published]
    public int ImageLibraryIndexFrame { get => _imageLibraryIndexFrame; set => SetImageLibraryIndexFrame(value); }

    [Published]
    public int ImageLibraryIndexLine { get => _imageLibraryIndexLine; set => SetImageLibraryIndexLine(value); }

    [Published]
    public int ImageLibraryIndexTexture { get => _imageLibraryIndexTexture; set => SetImageLibraryIndexTexture(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryLine
    {
        get => _imageLibraryLine;
        set
        {
            if (value != _imageLibraryLine)
            {
                Valid = false;
                _imageLibraryLine = value;
            }
        }
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTexture
    {
        get => _imageLibraryTexture;
        set
        {
            if (value != _imageLibraryTexture)
            {
                Valid = false;
                _imageLibraryTexture = value;
            }
        }
    }

    [Published]
    public Menu? PopupMenu { get; set; }
}

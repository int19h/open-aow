// Translated from AOWGauge.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: _min, _max, _position, _imageLibraryFrame, _imageLibraryTextureNormal, _imageLibraryTextureSelected, Style,
// _imageLibraryIndexFrame, _imageLibraryIndexTextureNormal, _imageLibraryIndexTextureSelected
public sealed partial class Gauge(Component owner) : Control(owner)
{
    private int _position;
    private InterfaceImageLibrary? _imageLibraryFrame;
    private InterfaceImageLibrary? _imageLibraryTextureNormal;
    private InterfaceImageLibrary? _imageLibraryTextureSelected;
    private GaugeType _style;
    private int _imageLibraryIndexTextureNormal;
    private int _imageLibraryIndexTextureSelected;

    // AOWGauge.pas:75
    public override void Validate()
    {
        if (_imageLibraryTextureNormal is not null)
        {
            _imageLibraryTextureNormal = _imageLibraryTextureNormal.CheckImageLibrary(_imageLibraryIndexTextureNormal, count: 1, sender: this);
        }

        if (_imageLibraryTextureSelected is not null)
        {
            _imageLibraryTextureSelected = _imageLibraryTextureSelected.CheckImageLibrary(_imageLibraryIndexTextureSelected, count: 1, sender: this);
        }

        if (_imageLibraryTextureNormal is not null && _imageLibraryTextureSelected is not null)
        {
            if (_imageLibraryFrame is not null)
            {
                _imageLibraryFrame = _imageLibraryFrame.CheckImageLibrary(ImageLibraryIndexFrame, count: 8, sender: this);
            }

            _style = _imageLibraryFrame is not null ? GaugeType.Normal : GaugeType.Borderless;

            Valid = true;
        }

        base.Validate();
    }

    // AOWGauge.pas:94
    public override void SetSize()
    {
        switch (_style)
        {
            case GaugeType.Normal:
                LibraryImage frameCorner = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame);
                LibraryImage frameBottom = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomLeft);
                if (frameCorner.Height + frameBottom.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(frameCorner.Height + frameBottom.Height);
                }

                LibraryImage frameRight = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                if (frameCorner.Width + frameRight.Width > WinWidth)
                {
                    SetWinWidthWithoutInvalidate(frameCorner.Width + frameRight.Width);
                }

                break;
            case GaugeType.Borderless:
            default:
                break;
        }

        if (Min + 1 > Max)
        {
            Max = Min + 1;
        }

        if (Min > _position)
        {
            _position = Min;
        }

        if (Max < _position)
        {
            _position = Max;
        }

        base.SetSize();
    }

    // AOWGauge.pas:183
    // { Draw: the filled width P is computed from Position without subtracting Min (original bug:
    //   the gauge is only right for Min = 0) }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                Rect oldClip = lockedSurface.ClipRectangle;
                int filledWidth;
                switch (_style)
                {
                    case GaugeType.Normal:
                        LibraryImage leftEdge = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                        LibraryImage rightEdge = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                        LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                        LibraryImage bottomEdge = ImageDraw.Required(_imageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                        filledWidth = (WinWidth - leftEdge.Width - rightEdge.Width) * _position / (Max - Min);
                        SizedRectangle frameRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                        if (Window.AbsoluteLeft + filledWidth + WinLeft + leftEdge.Width > lockedSurface.ClipRectangle.Left)
                        {
                            Rect clipRectangle = lockedSurface.ClipRectangle;
                            clipRectangle.Left = Window.AbsoluteLeft + filledWidth + WinLeft + leftEdge.Width;
                            lockedSurface.ClipRectangle = clipRectangle;
                        }

                        SizedRectangle normalTrackRectangle = new(Window.AbsoluteLeft + WinLeft + leftEdge.Width, Window.AbsoluteTop + WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
                        _imageLibraryTextureNormal!.DrawTiled(_imageLibraryIndexTextureNormal, area: normalTrackRectangle, ref lockedSurface);
                        lockedSurface.ClipRectangle = oldClip;
                        SizedRectangle normalFillRectangle = new(Window.AbsoluteLeft + WinLeft + leftEdge.Width, Window.AbsoluteTop + WinTop + topEdge.Height, filledWidth, WinHeight - topEdge.Height - bottomEdge.Height);
                        _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTextureSelected, area: normalFillRectangle, ref lockedSurface);
                        break;
                    case GaugeType.Borderless:
                        filledWidth = _position * WinWidth / (Max - Min);
                        if (Window.AbsoluteLeft + filledWidth + WinLeft > lockedSurface.ClipRectangle.Left)
                        {
                            Rect borderlessClipRectangle = lockedSurface.ClipRectangle;
                            borderlessClipRectangle.Left = Window.AbsoluteLeft + filledWidth + WinLeft;
                            lockedSurface.ClipRectangle = borderlessClipRectangle;
                        }

                        SizedRectangle borderlessRemainderRectangle = new(Window.AbsoluteLeft + filledWidth + WinLeft, Window.AbsoluteTop + WinTop, WinWidth - filledWidth, WinHeight);
                        _imageLibraryTextureNormal!.DrawTiled(_imageLibraryIndexTextureNormal, area: borderlessRemainderRectangle, ref lockedSurface);
                        lockedSurface.ClipRectangle = oldClip;
                        SizedRectangle borderlessFillRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, filledWidth, WinHeight);
                        _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTextureSelected, area: borderlessFillRectangle, ref lockedSurface);
                        break;
                    default:
                        break;
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Gauge)))
            {
                throw;
            }
        }
    }

    // AOWGauge.pas:237
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseDown(button, shift, x, y);
        }
    }

    // AOWGauge.pas:250
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AOWGauge.pas:262
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseMove(shift, x, y);
        }
    }

    // AOWGauge.pas:274
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AOWGauge.pas:150
    public void SetImageLibraryTextureNormal(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureNormal)
        {
            Valid = false;
            _imageLibraryTextureNormal = imageLibrary;
        }
    }

    // AOWGauge.pas:159
    public void SetImageLibraryTextureSelected(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureSelected)
        {
            Valid = false;
            _imageLibraryTextureSelected = imageLibrary;
        }
    }

    // AOWGauge.pas:123
    public void SetImageLibraryIndexTextureNormal(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTextureNormal)
        {
            _imageLibraryIndexTextureNormal = imageIndex;
            Valid = false;
        }
    }

    // AOWGauge.pas:132
    public void SetImageLibraryIndexTextureSelected(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTextureSelected)
        {
            _imageLibraryIndexTextureSelected = imageIndex;
            Valid = false;
        }
    }

    [Published]
    public int Min { get; set; }

    [Published]
    public int Max { get; set; } = 1;

    [Published]
    public int Position
    {
        get => _position;
        set
        {
            if (value != _position)
            {
                _position = value;
                if (_position > Max)
                {
                    _position = Max;
                }

                if (Min > _position)
                {
                    _position = Min;
                }

                IsDrawn = false;
            }
        }
    }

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
    public InterfaceImageLibrary? ImageLibraryTextureNormal { get => _imageLibraryTextureNormal; set => SetImageLibraryTextureNormal(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureSelected { get => _imageLibraryTextureSelected; set => SetImageLibraryTextureSelected(value); }

    [Published]
    public int ImageLibraryIndexFrame { get; set; }

    [Published]
    public int ImageLibraryIndexTNormal { get => _imageLibraryIndexTextureNormal; set => SetImageLibraryIndexTextureNormal(value); }

    [Published]
    public int ImageLibraryIndexTSelected { get => _imageLibraryIndexTextureSelected; set => SetImageLibraryIndexTextureSelected(value); }

    public enum GaugeType : byte
    {
        Normal = 0, Borderless = 1
    }
}

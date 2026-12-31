// Translated from AoWArnoLine.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// top, middle, bottom, copied line image library
public sealed class ArnoLine : Control
{
    private LibraryImage? _imageTop;
    private LibraryImage? _imageMiddle;
    private LibraryImage? _imageBottom;
    private readonly InterfaceImageLibrary _lineLibrary;

    // AoWArnoLine.pas:41
    public ArnoLine(Component owner) : base(owner) => _lineLibrary = new InterfaceImageLibrary(this);

    // AoWArnoLine.pas:53
    public override void Validate()
    {
        if (_imageTop is not null && _imageMiddle is not null && _imageBottom is not null)
        {
            _lineLibrary.Clear();
            LibraryImage topCopy = _imageTop.Copy();
            _lineLibrary.Add(topCopy);
            LibraryImage middleCopy = _imageMiddle.Copy();
            _lineLibrary.Add(middleCopy);
            LibraryImage bottomCopy = _imageBottom.Copy();
            _lineLibrary.Add(bottomCopy);
            Valid = true;
        }

        base.Validate();
    }

    // AoWArnoLine.pas:93
    public override void SetSize()
    {
        // Validate accepts the line only with its three images.
        SetWinWidthWithoutInvalidate(_imageTop!.Width);
        base.SetSize();
    }

    // AoWArnoLine.pas:99
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                Rect oldClip = lockedSurface.ClipRectangle;
                if (WinTop > lockedSurface.ClipRectangle.Top)
                {
                    Rect clipRectangle = lockedSurface.ClipRectangle;
                    clipRectangle.Top = WinTop;
                    lockedSurface.ClipRectangle = clipRectangle;
                }

                SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                _lineLibrary.DrawVerticalStrip(0, area: rectangle, ref lockedSurface);
                RaiseDraw(lockedSurface: lockedSurface);

                lockedSurface.ClipRectangle = oldClip;
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(ArnoLine)))
            {
                throw;
            }
        }
    }

    // AoWArnoLine.pas:66
    public void SetImageTop(LibraryImage? image)
    {
        if (image != _imageTop)
        {
            _imageTop = image;
            Valid = false;
        }
    }

    // AoWArnoLine.pas:75
    public void SetImageMiddle(LibraryImage? image)
    {
        if (image != _imageMiddle)
        {
            _imageMiddle = image;
            Valid = false;
        }
    }

    // AoWArnoLine.pas:84
    public void SetImageBottom(LibraryImage? image)
    {
        if (image != _imageBottom)
        {
            _imageBottom = image;
            Valid = false;
        }
    }

    [Published]
    public LibraryImage? ImageTop { get => _imageTop; set => SetImageTop(value); }

    [Published]
    public LibraryImage? ImageMiddle { get => _imageMiddle; set => SetImageMiddle(value); }

    [Published]
    public LibraryImage? ImageBottom { get => _imageBottom; set => SetImageBottom(value); }
}

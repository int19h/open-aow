// Translated from AoWVScroll.pas.
using System.ComponentModel;
using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: FVanishWhenFull, FILIInc (the increment button: down or right), FILIDec (the
// decrement button), FILTBack (the background of a scroll bar), FILLBack (the background line
// of a slider), FILITab (an icon tab), FILLTab (a line tab), F130 (the length of the track the
// tab moves in), F134 (the length of the tab), FMin, FMax, FSmallChange, FLargeChange,
// FPosition, F14C (the number of positions, FMax - FMin + 1), F150 (the updates the mouse
// button has been held. 0 when it is up), F151 (the part that was clicked: 1 the decrement
// button, 2 the track before the tab, 3 the track after it, 4 the increment button, 5 the tab),
// FDelay (the updates before a held button repeats), F154 (the position a click in the track
// pages to. the mouse offset into the tab while the tab is dragged), FNumberVisible, F15C
// (unused), ScrollType, ThumbStyle, _imageLibraryIndexIncrementUp, _imageLibraryIndexIncrementDown, _imageLibraryIndexDecrementUp,
// _imageLibraryIndexDecrementDown, _imageLibraryIndexBack, _thumbImageIndex
public partial class ScrollBar(Rtl.Component owner) : Control(owner)
{

    private InterfaceImageLibrary? _imageLibraryImageIncrement;
    private InterfaceImageLibrary? _imageLibraryImageDecrement;
    private InterfaceImageLibrary? _imageLibraryTileBack;
    private InterfaceImageLibrary? _imageLibraryLineBack;
    private InterfaceImageLibrary? _thumbImage;
    private InterfaceImageLibrary? _thumbStrip;

    public int TrackLength { get; protected set; }
    public int ThumbLength { get; protected set; }

    private int _min;
    private int _max = 1;
    private int _smallChange = 1;
    private int _largeChange = 1;
    private int _position;

    public int PositionCount { get; set; }
    public int HeldUpdateCount { get; protected set; }
    public int HeldPart { get; protected set; }

    public int TrackClickTarget { get; protected set; }

    private int _numberVisible = 1;

    public Style ScrollType { get; private set; }
    public ScrollBarThumbStyle ThumbStyle { get; private set; }

    private int _imageLibraryIndexIncrementUp;
    private int _imageLibraryIndexIncrementDown;
    private int _imageLibraryIndexDecrementUp;
    private int _imageLibraryIndexDecrementDown;
    private int _imageLibraryIndexBack;
    private int _thumbImageIndex;

    // AoWVScroll.pas:251
    // { Validate checks the image libraries and picks the kind of scroll bar: both buttons with a
    //   background and a tab make a scroll bar, both buttons alone make an increment/decrement pair,
    //   a background line with a tab makes a slider; anything else leaves the scroll bar invalid }
    public override void Validate()
    {
        if (_imageLibraryImageIncrement is not null)
        {
            _imageLibraryImageIncrement = _imageLibraryImageIncrement.CheckImageLibrary(_imageLibraryIndexIncrementUp, count: 1, sender: this);
        }

        if (_imageLibraryImageIncrement is not null)
        {
            _imageLibraryImageIncrement = _imageLibraryImageIncrement.CheckImageLibrary(_imageLibraryIndexIncrementDown, count: 1, sender: this);
        }

        if (_imageLibraryImageDecrement is not null)
        {
            _imageLibraryImageDecrement = _imageLibraryImageDecrement.CheckImageLibrary(_imageLibraryIndexDecrementUp, count: 1, sender: this);
        }

        if (_imageLibraryImageDecrement is not null)
        {
            _imageLibraryImageDecrement = _imageLibraryImageDecrement.CheckImageLibrary(_imageLibraryIndexDecrementDown, count: 1, sender: this);
        }

        if (_imageLibraryTileBack is not null)
        {
            _imageLibraryTileBack = _imageLibraryTileBack.CheckImageLibrary(_imageLibraryIndexBack, count: 1, sender: this);
        }

        if (_imageLibraryLineBack is not null)
        {
            _imageLibraryLineBack = _imageLibraryLineBack.CheckImageLibrary(_imageLibraryIndexBack, count: 3, sender: this);
        }

        if (_thumbImage is not null)
        {
            _thumbImage = _thumbImage.CheckImageLibrary(_thumbImageIndex, count: 3, sender: this);
        }

        if (_thumbStrip is not null)
        {
            _thumbStrip = _thumbStrip.CheckImageLibrary(_thumbImageIndex, count: 3, sender: this);
        }

        ThumbStyle = _thumbImage is not null ? ScrollBarThumbStyle.Icon : ScrollBarThumbStyle.Bar;

        if (_imageLibraryImageIncrement is not null && _imageLibraryImageDecrement is not null)
        {
            Valid = true;
            ScrollType = _imageLibraryTileBack is not null && (_thumbImage is not null || _thumbStrip is not null) ? Style.Scroll : Style.IncrementDecrement;
        }
        else
        {
            if (_imageLibraryLineBack is not null && (_thumbImage is not null || _thumbStrip is not null))
            {
                Valid = true;
                ScrollType = Style.Slider;
            }
        }

        base.Validate();
    }

    // AoWVScroll.pas:351
    // { Update repeats the action of a held mouse button once the button has been held for Delay
    //   updates: a button steps by SmallChange, the track pages by LargeChange up to the position that
    //   was clicked }
    public override void Update()
    {
        if (Visible && HeldUpdateCount > 0)
        {
            if (HeldUpdateCount < Delay)
            {
                HeldUpdateCount = (HeldUpdateCount + 1).TruncateToByte();
            }
            else
            {
                switch (HeldPart)
                {
                    case 1:
                        ApplySmallStep(true);
                        break;
                    case 4:
                        ApplySmallStep(false);
                        break;
                    case 2:
                        _position -= _largeChange;
                        if (TrackClickTarget > _position)
                        {
                            _position = TrackClickTarget;
                            HeldUpdateCount = 0;
                        }

                        IsDrawn = false;
                        RaiseChange();

                        break;
                    case 3:
                        _position += _largeChange;
                        if (TrackClickTarget + 1 < _position)
                        {
                            _position = TrackClickTarget + 1;
                            HeldUpdateCount = 0;
                        }

                        IsDrawn = false;
                        RaiseChange();

                        break;
                    default:
                        break;
                }
            }
        }

        base.Update();
    }

    // AoWVScroll.pas:194
    public virtual void SetImageLibraryIndexIncrementUp(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexIncrementUp)
        {
            _imageLibraryIndexIncrementUp = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:203
    public virtual void SetImageLibraryIndexIncrementDown(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexIncrementDown)
        {
            _imageLibraryIndexIncrementDown = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:212
    public virtual void SetImageLibraryIndexDecrementUp(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexDecrementUp)
        {
            _imageLibraryIndexDecrementUp = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:221
    public virtual void SetImageLibraryIndexDecrementDown(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexDecrementDown)
        {
            _imageLibraryIndexDecrementDown = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:230
    public virtual void SetImageLibraryIndexBack(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexBack)
        {
            _imageLibraryIndexBack = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:239
    public virtual void SetThumbImageIndex(int imageIndex)
    {
        if (imageIndex != _thumbImageIndex)
        {
            _thumbImageIndex = imageIndex;
            Valid = false;
        }
    }

    // AoWVScroll.pas:140
    public virtual void SetImageLibraryImageIncrement(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryImageIncrement)
        {
            Valid = false;
            _imageLibraryImageIncrement = imageLibrary;
        }
    }

    // AoWVScroll.pas:149
    public virtual void SetImageLibraryImageDecrement(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryImageDecrement)
        {
            Valid = false;
            _imageLibraryImageDecrement = imageLibrary;
        }
    }

    // AoWVScroll.pas:158
    public virtual void SetImageLibraryTileBack(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTileBack)
        {
            Valid = false;
            _imageLibraryTileBack = imageLibrary;
        }
    }

    // AoWVScroll.pas:289
    public void SetSmallChange(int smallChange)
    {
        if (smallChange < 1)
        {
            smallChange = 1;
        }

        _smallChange = smallChange;
    }

    // AoWVScroll.pas:296
    public void SetLargeChange(int largeChange)
    {
        if (largeChange < 1)
        {
            largeChange = 1;
        }

        _largeChange = largeChange;
    }

    // AoWVScroll.pas:303
    public void SetMin(int minimum)
    {
        if (minimum > _max)
        {
            minimum = _max;
        }

        if (minimum != _min)
        {
            _min = minimum;
            Sized = false;
        }
    }

    // AoWVScroll.pas:314
    public void SetMax(int maximum)
    {
        if (maximum < _min)
        {
            maximum = _min;
        }

        if (maximum != _max)
        {
            _max = maximum;
            Sized = false;
        }
    }

    // AoWVScroll.pas:325
    public void SetNumberVisible(int numberVisible)
    {
        if (numberVisible > _max - _min + 1)
        {
            numberVisible = _max - _min + 1;
        }

        if (numberVisible < 1)
        {
            numberVisible = 1;
        }

        if (numberVisible != _numberVisible)
        {
            _numberVisible = numberVisible;
            Sized = false;
        }
    }

    // AoWVScroll.pas:338
    public void SetPosition(int position)
    {
        _position = position;
        if (_position + _numberVisible > _max - _min + 1)
        {
            _position = _max - _min - _numberVisible + 1;
        }

        if (_position < 0)
        {
            _position = 0;
        }

        IsDrawn = false;
    }

    [Published]
    [DefaultValue(20)]
    public int Delay { get; set; } = 20;

    [Published]
    public int Min { get => _min; set => SetMin(value); }

    internal void SetMinUnclamped(int minimum) => _min = minimum;

    [Published]
    public int Max { get => _max; set => SetMax(value); }

    internal void SetMaxUnclamped(int maximum) => _max = maximum;

    [Published]
    public int SmallChange { get => _smallChange; set => SetSmallChange(value); }

    internal void SetSmallChangeUnclamped(int smallChange) => _smallChange = smallChange;

    [Published]
    public int LargeChange { get => _largeChange; set => SetLargeChange(value); }

    [Published]
    public int Position { get => _position; set => SetPosition(value); }

    protected internal void SetPositionUnclamped(int position) => _position = position;

    [Published]
    public int NumberVisible { get => _numberVisible; set => SetNumberVisible(value); }

    protected internal void SetNumberVisibleUnclamped(int numberVisible) => _numberVisible = numberVisible;

    [Published]
    public bool VanishWhenFull { get; set; }

    [Published]
    public InterfaceImageLibrary? ImageLibraryImageIncrement { get => _imageLibraryImageIncrement; set => SetImageLibraryImageIncrement(value); }

    internal void SetImageLibraryImageIncrementWithoutInvalidate(InterfaceImageLibrary imageLibrary) => _imageLibraryImageIncrement = imageLibrary;

    [Published]
    public InterfaceImageLibrary? ImageLibraryImageDecrement { get => _imageLibraryImageDecrement; set => SetImageLibraryImageDecrement(value); }

    internal void SetImageLibraryImageDecrementWithoutInvalidate(InterfaceImageLibrary imageLibrary) => _imageLibraryImageDecrement = imageLibrary;

    [Published]
    public InterfaceImageLibrary? ImageLibraryTileBack { get => _imageLibraryTileBack; set => SetImageLibraryTileBack(value); }

    [Published]
    public virtual InterfaceImageLibrary? ImageLibraryLineBack
    {
        get => _imageLibraryLineBack;
        set
        {
            if (value != _imageLibraryLineBack)
            {
                Valid = false;
                _imageLibraryLineBack = value;
            }
        }
    }

    [Published]
    public virtual InterfaceImageLibrary? ThumbImage
    {
        get => _thumbImage;
        set
        {
            if (value != _thumbImage)
            {
                Valid = false;
                _thumbImage = value;
            }
        }
    }

    [Published]
    public virtual InterfaceImageLibrary? ThumbStrip
    {
        get => _thumbStrip;
        set
        {
            if (value != _thumbStrip)
            {
                Valid = false;
                _thumbStrip = value;
            }
        }
    }

    [Published]
    public int ImageLibraryIndexIncrementUp { get => _imageLibraryIndexIncrementUp; set => SetImageLibraryIndexIncrementUp(value); }

    [Published]
    public int ImageLibraryIndexIncrementDown { get => _imageLibraryIndexIncrementDown; set => SetImageLibraryIndexIncrementDown(value); }

    [Published]
    public int ImageLibraryIndexDecrementUp { get => _imageLibraryIndexDecrementUp; set => SetImageLibraryIndexDecrementUp(value); }

    [Published]
    public int ImageLibraryIndexDecrementDown { get => _imageLibraryIndexDecrementDown; set => SetImageLibraryIndexDecrementDown(value); }

    [Published]
    public int ImageLibraryIndexBack { get => _imageLibraryIndexBack; set => SetImageLibraryIndexBack(value); }

    [Published]
    public int ThumbImageIndex { get => _thumbImageIndex; set => SetThumbImageIndex(value); }

    public enum Style : byte
    {
        Scroll = 0, Slider = 1, IncrementDecrement = 2
    }
}

public enum ScrollBarThumbStyle : byte
{
    Icon = 0, Bar = 1
}

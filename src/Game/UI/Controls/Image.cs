// Translated from AoWImage.pas.
using Aow.Game.Draw.Images;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The AoWImage unit of aowInt.dpl: TAOWImage, a control that shows one image of an image
//   library as a texture filling its rectangle, or plays the images AnimStart..AnimEnd as an
//   animation, one image every AnimationFrameDelay updates. Its mouse events get coordinates relative
//   to the control. }
// Fields: FAnimate, FAnimFrameDelay, FFrameCount (updates left until the next image),
// _animationStart, _currentImage, _animationEnd, _imageLibrary
public sealed partial class Image(Component? owner) : Control(owner)
{
    private bool _animate;
    private int _frameCount;
    private int _animationStart;
    private int _currentImage;
    private int _animationEnd;

    // AoWImage.pas:79
    public override void SetSize()
    {
        if (WinWidth == 0 || WinHeight == 0)
        {
            LibraryImage current = ImageDraw.Required(_imageLibrary, index: _currentImage);
            if (WinWidth == 0)
            {
                SetWinWidthWithoutInvalidate(current.Width);
            }

            if (WinHeight == 0)
            {
                SetWinHeightWithoutInvalidate(current.Height);
            }
        }

        base.SetSize();
    }

    // AoWImage.pas:145
    public override void Update()
    {
        if (Visible && _animate)
        {
            if (_frameCount > 0)
            {
                _frameCount -= 1;
            }
            else
            {
                _frameCount = AnimationFrameDelay;
                int nextFrame = _currentImage + 1;
                if (nextFrame > _animationEnd)
                {
                    nextFrame = _animationStart;
                }

                SetCurrent(nextFrame);
            }
        }

        base.Update();
    }

    // AoWImage.pas:163
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseDown(button, shift, x - Window.AbsoluteLeft - WinLeft, y - Window.AbsoluteTop - WinTop);
        }
    }

    // AoWImage.pas:177
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        Redraw = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWImage.pas:190
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseMove(shift, x - Window.AbsoluteLeft - WinLeft, y - Window.AbsoluteTop - WinTop);
        }
    }

    // AoWImage.pas:203
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWImage.pas:88
    public void SetAnimation(bool isAnimated)
    {
        if (isAnimated != _animate)
        {
            _animate = isAnimated;
            Valid = false;
        }
    }

    // AoWImage.pas:97
    public void SetStart(int animationStart)
    {
        if (animationStart < 0)
        {
            animationStart = 0;
        }

        if (animationStart != _animationStart)
        {
            _animationStart = animationStart;
            Valid = false;
        }
    }

    // AoWImage.pas:108
    public void SetCurrent(int currentImage)
    {
        if (currentImage < _animationStart)
        {
            currentImage = _animationStart;
        }

        if (currentImage != _currentImage)
        {
            _currentImage = currentImage;
            IsDrawn = false;
        }
    }

    // AoWImage.pas:119
    public void SetEnd(int animationEnd)
    {
        if (animationEnd != _animationEnd)
        {
            _animationEnd = animationEnd;
            Valid = false;
        }
    }

    [Published]
    public int AnimationStart { get => _animationStart; set => SetStart(value); }

    [Published]
    public int CurrentImage { get => _currentImage; set => SetCurrent(value); }

    [Published]
    public int AnimationEnd { get => _animationEnd; set => SetEnd(value); }

    [Published]
    public bool Animate { get => _animate; set => SetAnimation(value); }

    [Published]
    public int AnimationFrameDelay { get; set; }
}

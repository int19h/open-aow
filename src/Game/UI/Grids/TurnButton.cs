// Translated from TurnButton.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Grids;

// { ot=1 }
// library, current player, last player, animating, animation phase, frame offset, done event,
// change event, checked, animation frame
public sealed partial class TurnButton(Component? owner) : Control(owner)
{

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private ImageLibrary? _imageLibrary;
    private int _animationPhase;
    private int _frameOffset = 11;
    [Published]
    public event EventHandler? AnimationEnded;
    [Published]
    public new event NotifyEvent<TurnButton>? Changed;

    public bool ButtonChecked { get; set; }
    public int AnimationFrame { get; set; }

    // TurnButton.pas:60
    public override void Validate()
    {
        if (_imageLibrary is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // TurnButton.pas:66
    public override void SetSize()
    {
        LibraryImage face = ImageDraw.Required(_imageLibrary, index: 0);
        SetWinWidthWithoutInvalidate(face.Width);
        SetWinHeightWithoutInvalidate(face.Height);
        base.SetSize();
    }

    // TurnButton.pas:79
    public override void Update()
    {
        base.Update();
        if (Visible)
        {
            switch (_animationPhase)
            {
                case 0:
                    if (LastPlayer != CurrentPlayer)
                    {
                        AnimationFrame = LastPlayer * 7;
                        _frameOffset = 11;
                        _animationPhase = 1;
                        Animating = true;
                        IsDrawn = false;
                    }

                    break;
                case 1:
                    AnimationFrame += 1;
                    IsDrawn = false;
                    if ((LastPlayer * 7) + 5 < AnimationFrame)
                    {
                        AnimationFrame = 0;
                        _animationPhase = 2;
                        _frameOffset = 0;
                    }

                    break;
                case 2:
                    AnimationFrame += 1;
                    IsDrawn = false;
                    if (AnimationFrame > 10)
                    {
                        _animationPhase = 3;
                        AnimationFrame = (CurrentPlayer * 7) + 5;
                        _frameOffset = 11;
                    }

                    break;
                case 3:
                    AnimationFrame -= 1;
                    IsDrawn = false;
                    if (CurrentPlayer * 7 > AnimationFrame)
                    {
                        AnimationFrame = CurrentPlayer * 7;
                        _animationPhase = 0;
                        _frameOffset = 11;
                        LastPlayer = CurrentPlayer;
                        Animating = false;
                        AnimationEnded?.Invoke(this, e: EventArgs.Empty);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    // TurnButton.pas:132
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Visible && Valid)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                if (!Animating && ButtonChecked)
                {
                    ImageDraw.Required(_imageLibrary, index: _frameOffset + (CurrentPlayer * 7) + 6).ShowClipped(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, lockedSurface);
                }
                else
                {
                    ImageDraw.Required(_imageLibrary, index: _frameOffset + AnimationFrame).ShowClipped(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, lockedSurface);
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(TurnButton)))
            {
                throw;
            }
        }
    }

    // TurnButton.pas:151
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (button == MouseButton.Left && shift.AllowsCommand && Press())
            {
                RaiseMouseDown(button, shift, x, y);
            }
        }
    }

    // TurnButton.pas:169
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // TurnButton.pas:180
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x >= Window.AbsoluteLeft + WinLeft && x <= Window.AbsoluteLeft + WinLeft + WinWidth - 1 && y >= Window.AbsoluteTop + WinTop && y <= Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            Handled = true;
            RaiseMouseMove(shift, x, y);
        }
    }

    [Published]
    public ImageLibrary? ImageLibrary
    {
        get => _imageLibrary;
        set => _imageLibrary = value ?? null;
    }

    [Published]
    public int CurrentPlayer { get; set; }

    [Published]
    public int LastPlayer { get; set; }

    [Published]
    public bool Animating { get; set; }

    [Published]
    public override bool Checked { get => ButtonChecked; set => ButtonChecked = value; }
}

// Translated from AoWButton.pas.
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: OnClick
public sealed partial class Button(Component? owner) : BaseButton(owner)
{
    [Published]
    public event EventHandler? Clicked;

    internal bool HasClickHandlers => Clicked is not null;

    internal void RaiseClick() => Clicked?.Invoke(this, e: EventArgs.Empty);

    // AoWButton.pas:239
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        Lit = false;
        if (!Window.Handled)
        {
            if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
            {
                Handled = true;
                if (button == MouseButton.Left)
                {
                    IsMouseDown = true;
                    Checked = true;
                    IsDrawn = false;
                    Redraw = true;
                }

                RaiseMouseDown(button, shift, x, y);
            }
        }
    }

    // AoWButton.pas:261
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        Checked = false;
        Lit = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (button == MouseButton.Left)
            {
                if (IsMouseDown && Clicked is not null)
                {
                    Clicked(this, e: EventArgs.Empty);
                }

                IsDrawn = false;
            }

            RaiseMouseUp(button, shift, x, y);
        }

        if (IsMouseDown)
        {
            IsDrawn = false;
        }

        IsMouseDown = false;
    }

    protected override void ReleaseOwnPress()
    {
        if (IsMouseDown)
        {
            Checked = false;
            IsDrawn = false;
        }

        base.ReleaseOwnPress();
    }

    // AoWButton.pas:284
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        bool wasChecked = Checked;
        bool wasLit = Lit;
        Redraw = false;
        if (Window.Handled || x < Window.AbsoluteLeft + WinLeft || x > Window.AbsoluteLeft + WinLeft + WinWidth - 1 || y < Window.AbsoluteTop + WinTop || y > Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            Checked = false;
            Lit = false;
        }
        else
        {
            Handled = true;
            Checked = IsMouseDown;
            Lit = !IsMouseDown;
            Redraw = true;
            RaiseMouseMove(shift, x, y);
        }

        if (wasLit != Lit || wasChecked != Checked)
        {
            IsDrawn = false;
        }
    }
}

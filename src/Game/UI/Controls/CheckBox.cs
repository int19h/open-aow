// Translated from AoWCheckBox.pas.
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The AoWCheckBox unit of aowInt.dpl: TAOWCheckBox, a button that toggles its down state
//   (Checked) on a left click; with a RadioIndex above 0 it is a radio button, which only turns
//   on, and its window turns off the other radio buttons of the group (RadioChange). A right
//   click opens its PopupMenu at the mouse, kept inside the window manager. }
// Fields: OnDoubleClick
public sealed partial class CheckBox(Component? owner) : BaseButton(owner)
{
    [Published]
    public event EventHandler? DoubleClicked;

    // AoWCheckBox.pas:51
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        Lit = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight && Valid && Visible)
        {
            Handled = true;
            if (button == MouseButton.Left && !shift.AllowsCommand && (RequiresTap || Window.RequiresTap))
            {
                return;
            }

            RaiseMouseDown(button, shift, x, y);

            if (button == MouseButton.Left)
            {
                if (RadioIndex > 0)
                {
                    if (!base.Checked)
                    {
                        base.Checked = true;
                        RaiseChange();

                        base.Checked = !base.Checked;
                        Checked = !base.Checked;
                    }
                }
                else
                {
                    base.Checked = !base.Checked;
                    RaiseChange();

                    base.Checked = !base.Checked;
                    Checked = !base.Checked;
                }

                if ((shift & ShiftStates.Double) == ShiftStates.Double)
                {
                    DoubleClicked?.Invoke(this, e: EventArgs.Empty);
                }
            }
            else
            {
                if (button == MouseButton.Right && PopupMenu is not null)
                {
                    PopupMenu.WinLeft = x;
                    PopupMenu.WinTop = y;
                    PopupMenu.SetPopupOwner(this);
                    if (PopupMenu.WindowManagerOrNull is not null)
                    {
                        if (PopupMenu.WinLeft + PopupMenu.WinWidth > PopupMenu.WindowManager.WinWidth)
                        {
                            PopupMenu.SetWinLeftWithoutInvalidate(x - PopupMenu.WinWidth);
                        }

                        if (PopupMenu.WinTop + PopupMenu.WinHeight > PopupMenu.WindowManager.WinHeight)
                        {
                            PopupMenu.SetWinTopWithoutInvalidate(y - PopupMenu.WinHeight);
                        }
                    }

                    PopupMenu.Visible = true;
                }
            }
        }
    }

    // AoWCheckBox.pas:105
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        Lit = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight && Valid && Visible)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWCheckBox.pas:119
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        bool oldLit = Lit;
        if (x < Window.AbsoluteLeft + WinLeft || x > Window.AbsoluteLeft + WinLeft + WinWidth - 1 || y < Window.AbsoluteTop + WinTop || y > Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            Lit = false;
        }
        else
        {
            Handled = true;
            // The window or the panel that the box lies in passes the mouse on.
            Lit = !base.Checked && !OwnerComponent!.Handled;
            RaiseMouseMove(shift, x, y);
        }

        Redraw = Lit;
        if (oldLit != Lit)
        {
            IsDrawn = false;
        }
    }

    // AoWCheckBox.pas:38
    public void SetChecked(bool isChecked)
    {
        if (isChecked != base.Checked)
        {
            base.Checked = isChecked;
            IsDrawn = false;
            if (RadioIndex > 0)
            {
                if (WindowOrNull is not null)
                {
                    if (base.Checked)
                    {
                        Window.RadioChange(this);
                    }
                }
            }
        }
    }

    [Published]
    public override bool Checked { get => base.Checked; set => SetChecked(value); }
}

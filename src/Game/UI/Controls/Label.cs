// Translated from AoWLabel.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The AoWLabel unit of aowInt.dpl: TAOWLabel, a line of text in an image library font; it
//   sizes itself to its text. }
// no fields of its own
public sealed partial class Label(Component owner) : Control(owner)
{

    // AoWLabel.pas:38
    public override void Validate()
    {
        if (FontOrNull is not null)
        {
            Valid = true;
        }

        Masked = true;
        base.Validate();
    }

    // AoWLabel.pas:46
    public override void SetSize()
    {
        SetWinWidthWithoutInvalidate(base.Font.GetTextWidth(base.Text));
        SetWinHeightWithoutInvalidate(base.Font.GetTextHeight(base.Text));
        base.SetSize();
    }

    // AoWLabel.pas:72
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                base.Font.Color = Color;
                base.Font.SetText(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, base.Text, lockedSurface);
                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Label)))
            {
                throw;
            }
        }
    }

    // AoWLabel.pas:90
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseDown(button, shift, x, y);
        }
    }

    // AoWLabel.pas:103
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWLabel.pas:115
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = CaptureInput;
            RaiseMouseMove(shift, x, y);
        }
    }

    // AoWLabel.pas:128
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWLabel.pas:53
    public void SetFont(ImageLibraryFont? font)
    {
        if (font != base.Font)
        {
            base.Font = font;
            Valid = false;
        }
    }

    // AoWLabel.pas:62
    public void SetText(string text)
    {
        if (base.Text != text)
        {
            base.Text = text;
            Sized = false;
            Aligned = false;
        }
    }

    [Published]
    [AllowNull]
    public override ImageLibraryFont Font { get => base.Font; set => SetFont(value); }

    [Published]
    public override string Text { get => base.Text; set => SetText(value); }
}

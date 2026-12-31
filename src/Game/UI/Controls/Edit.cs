// Translated from AoWEdit.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.UI.Controls;

// { The AoWEdit unit of aowInt.dpl: TAOWEdit, a one-line edit box drawn from an edit library (a
//   horizontal line of three images) with its text in AOWFont. It scrolls the text so that the
//   part after FFirstChar fits, shows a blinking cursor character while it has the input focus
//   (FRedraw), takes the focus on a click and loses it on a click outside, and handles the
//   cursor keys, Delete, Backspace, Return and Ctrl+V (paste the clipboard text). }
// Fields: FMaxChars (0: no limit), FCursorChar, FPassWordChar (#0: show the text), FCursorShown
// (the blink state of the cursor), FBlinkDelay (updates between two blinks), FBlinkCount,
// FShownChars (the characters from FFirstChar to the end), FFirstChar (the first character
// shown), FEditable, FILEdit, FOnExit, FOnReturn, FILIndex, FCursorPos (the cursor position
// counted from FFirstChar). FRedraw is the input focus
public sealed partial class Edit(Component? owner) : Control(owner)
{

    private bool _cursorShown = true;
    private int _blinkCount;
    private int _shownChars;

    public int FirstChar { get; set; }

    private InterfaceImageLibrary? _imageLibraryEdit;
    [Published]
    public event EventHandler? FocusLost;
    [Published]
    public event EventHandler? ReturnPressed;
    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _imageLibraryIndex;
    private int _cursorPosition;

    // AoWEdit.pas:87
    public override void Validate()
    {
        if (_imageLibraryEdit is not null)
        {
            _imageLibraryEdit = _imageLibraryEdit.CheckImageLibrary(_imageLibraryIndex, count: 3, sender: this);
        }

        if (_imageLibraryEdit is not null && FontOrNull is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AoWEdit.pas:96
    public override void SetSize()
    {
        LibraryImage editLeft = ImageDraw.Required(_imageLibraryEdit, index: _imageLibraryIndex);
        LibraryImage editRight = ImageDraw.Required(_imageLibraryEdit, index: _imageLibraryIndex + 2);
        if (editLeft.Width + editRight.Width > WinWidth)
        {
            SetWinWidthWithoutInvalidate(editLeft.Width + editRight.Width);
        }

        SetWinHeightWithoutInvalidate(editLeft.Height);
        FirstChar = 1;
        if (base.Text.Length < _cursorPosition)
        {
            _cursorPosition = base.Text.Length;
        }

        if (Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length - FirstChar)) > WinWidth - (2 * BorderWidth) - 1)
        {
            while (FirstChar <= base.Text.Length && Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length)) > WinWidth - (2 * BorderWidth) - 1)
            {
                FirstChar += 1;
            }
        }

        _shownChars = base.Text.Length - FirstChar + 1;
        base.SetSize();
    }

    // AoWEdit.pas:137
    public override void Update()
    {
        base.Update();
        if (Visible && Editable && BlinkDelay > 0 && Redraw)
        {
            _blinkCount += 1;
            if (_blinkCount > BlinkDelay)
            {
                IsDrawn = false;
                _blinkCount = 0;
                _cursorShown = !_cursorShown;
            }
        }
    }

    // AoWEdit.pas:155
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                // Validate accepts the control, and picks its style, by the libraries that it has.
                _imageLibraryEdit!.DrawHorizontalStrip(_imageLibraryIndex, area: rectangle, ref lockedSurface);
                Rect oldClip = lockedSurface.ClipRectangle;
                LibraryImage editRight = ImageDraw.Required(_imageLibraryEdit, index: _imageLibraryIndex + 2);
                if (Window.AbsoluteLeft + WinLeft + WinWidth - editRight.Width < oldClip.Right)
                {
                    Rect clipRectangle = lockedSurface.ClipRectangle;
                    clipRectangle.Right = Window.AbsoluteLeft + WinLeft + WinWidth - editRight.Width;
                    lockedSurface.ClipRectangle = clipRectangle;
                }

                Font.Color = Color;
                if (PassWordChar == 0)
                {
                    Font.SetText(Window.AbsoluteLeft + WinLeft + BorderWidth, Window.AbsoluteTop + WinTop + BorderHeight, text: Copy(base.Text, index: FirstChar, count: _shownChars), lockedSurface);
                }
                else
                {
                    string passwordText = "";
                    for (int i = 0, last = _shownChars - 1; i <= last; i++)
                    {
                        passwordText += Cp1252.Text((byte)PassWordChar);
                    }

                    Font.SetText(Window.AbsoluteLeft + WinLeft + BorderWidth, Window.AbsoluteTop + WinTop + BorderHeight, text: passwordText, lockedSurface);
                }

                lockedSurface.ClipRectangle = oldClip;
                if (Editable && Redraw && _cursorShown)
                {
                    int textWidth = Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: _cursorPosition));
                    Font.SetText(Window.AbsoluteLeft + WinLeft + BorderWidth + textWidth, Window.AbsoluteTop + WinTop + BorderHeight, text: Cp1252.Text(CursorChar), lockedSurface);
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Edit)))
            {
                throw;
            }
        }
    }

    // AoWEdit.pas:197
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int X, int Y)
    {
        base.CheckMouseDown(button, shift, X, Y);
        Handled = false;
        IsMouseDown = false;
        bool oldRedraw = Redraw;
        if (X > Window.AbsoluteLeft + WinLeft - 1 && X < Window.AbsoluteLeft + WinLeft + WinWidth && Y > Window.AbsoluteTop + WinTop - 1 && Y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (Valid && Visible)
            {
                if (button == MouseButton.Left)
                {
                    if (Editable)
                    {
                        Redraw = true;
                    }

                    int textWidth = Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length));
                    if (X > Window.AbsoluteLeft + WinLeft + BorderWidth + textWidth)
                    {
                        FirstChar = 1;
                        if (Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length - FirstChar)) > WinWidth - (2 * BorderWidth) - 1)
                        {
                            while (FirstChar <= base.Text.Length && Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length)) > WinWidth - (2 * BorderWidth) - 1)
                            {
                                FirstChar += 1;
                            }
                        }

                        _cursorPosition = base.Text.Length - FirstChar + 1;
                    }
                    else
                    {
                        int characterIndex = 0;
                        int prefixWidth = Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: characterIndex + 1));
                        while (X > Window.AbsoluteLeft + WinLeft + BorderWidth + prefixWidth && base.Text.Length > characterIndex + FirstChar - 1)
                        {
                            characterIndex += 1;
                            prefixWidth = Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: characterIndex + 1));
                        }

                        _cursorPosition = characterIndex;
                    }

                    _cursorShown = Editable;
                    _blinkCount = 0;
                    IsDrawn = false;
                }

                RaiseMouseDown(button, shift, X, Y);
            }
        }
        else
        {
            if (_cursorShown)
            {
                _cursorShown = false;
                FocusLost?.Invoke(this, e: EventArgs.Empty);
            }

            Redraw = false;
        }

        if (Redraw != oldRedraw)
        {
            IsDrawn = false;
        }
    }

    // AoWEdit.pas:261
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWEdit.pas:273
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (Visible && x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (Editable)
            {
                Window.Cursor = -4;
            }

            RaiseMouseMove(shift, x, y);
        }
    }

    // AoWEdit.pas:289
    public override byte CheckKeyPress(byte key)
    {
        Handled = Redraw;
        if (Editable && Redraw && Valid && Visible)
        {
            _cursorShown = true;
            if (key == Cp1252.Byte('\b'))
            {
                if (_cursorPosition > 0)
                {
                    base.Text = Copy(base.Text, index: 1, count: _cursorPosition + FirstChar - 2) + Copy(base.Text, index: _cursorPosition + FirstChar, count: base.Text.Length - _cursorPosition - FirstChar + 1);
                    _cursorPosition = _cursorPosition + FirstChar - 2;
                }

                FirstChar = 1;
            }
            else if (key == Cp1252.Byte('\r'))
            {
                _cursorShown = false;
                Redraw = false;
                ReturnPressed?.Invoke(this, e: EventArgs.Empty);
            }
            else
            {
                switch (key)
                {
                    case >= 0 and <= 7:
                    case >= 9 and <= 12:
                    case >= 14 and <= 31:
                        break;
                    default:
                        int characterCode = key;
                        InsertText(Cp1252.Text((byte)characterCode));
                        break;
                }
            }

            ScrollAfterTyping();

            _blinkCount = 0;
            IsDrawn = false;
            key = RaiseKeyPress(key);

            RaiseChange();
        }

        return key;
    }

    // AoWEdit.pas:113
    public void SetGText(string value)
    {
        base.Text = value;
        Sized = false;
    }

    [Published]
    public override string Text { get => base.Text; set => SetGText(value); }

    [Published]
    public int MaxChars { get; set; }

    [Published]
    public byte CursorChar { get; set; } = 124;

    [Published]
    public int BlinkDelay { get; set; }

    [Published]
    public bool Editable { get; set; } = true;

    [Published]
    public InterfaceImageLibrary? ImageLibraryEdit
    {
        get => _imageLibraryEdit;
        set
        {
            if (value != _imageLibraryEdit)
            {
                Valid = false;
                _imageLibraryEdit = value;
            }
        }
    }

    [Published]
    public int ImageLibraryIndex
    {
        get => _imageLibraryIndex;
        set
        {
            if (value != _imageLibraryIndex)
            {
                _imageLibraryIndex = value;
                Valid = false;
            }
        }
    }

    [Published]
    public int PassWordChar { get; set; }

    private void InsertText(string text)
    {
        string accepted = "";
        foreach (char character in text)
        {
            if (Cp1252.IsMapped(character) && Cp1252.Byte(character) >= 32 && (MaxChars == 0 || base.Text.Length + accepted.Length < MaxChars))
            {
                accepted += character;
            }
        }

        if (accepted.Length == 0)
        {
            return;
        }

        base.Text = Copy(base.Text, index: 1, count: FirstChar + _cursorPosition - 1) + accepted + Copy(base.Text, index: FirstChar + _cursorPosition, count: base.Text.Length - _cursorPosition - FirstChar + 1);
        _cursorPosition += accepted.Length + FirstChar - 1;
        FirstChar = 1;
    }

    private void ScrollAfterTyping()
    {
        while (FirstChar <= base.Text.Length && Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: base.Text.Length)) > WinWidth - (2 * BorderWidth) - 1)
        {
            FirstChar += 1;
            _cursorPosition -= 1;
        }

        _shownChars = base.Text.Length - FirstChar + 1;
        _cursorPosition = Math.Max(_cursorPosition, 0);
    }

    // AoWEdit.pas:350
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public override VirtualKey CheckKeyDown(VirtualKey key, ShiftStates shift)
    {
        Handled = Redraw;
        if (!Editable || !Redraw || !Valid || !Visible)
        {
            return key;
        }

        switch (key)
        {
            case VirtualKey.Left:
                if (_cursorPosition > 0)
                {
                    _cursorPosition--;
                }
                else if (FirstChar > 1)
                {
                    FirstChar--;
                }

                break;
            case VirtualKey.Right:
                if (FirstChar + _cursorPosition <= base.Text.Length)
                {
                    _cursorPosition++;
                }

                while (FirstChar <= base.Text.Length && Font.GetTextWidth(Copy(base.Text, index: FirstChar, count: _cursorPosition)) > WinWidth - (2 * BorderWidth) - 1)
                {
                    FirstChar++;
                    _cursorPosition--;
                }

                _cursorPosition = Math.Max(_cursorPosition, 0);
                break;
            case VirtualKey.Delete:
                if (_cursorPosition < base.Text.Length)
                {
                    base.Text = Copy(base.Text, index: 1, count: _cursorPosition + FirstChar - 1) +
                        Copy(base.Text, index: _cursorPosition + FirstChar + 1, count: base.Text.Length - _cursorPosition - FirstChar);
                    _cursorPosition += FirstChar - 1;
                    FirstChar = 1;
                }
                break;
            default:
                // Lowercase v is the character, and it shares its code with F7. The test keeps both.
                if (shift.Contains(ShiftStates.Control) && (key == VirtualKey.V || (ushort)key == 'v'))
                {
                    InsertText(Clipboard.Text);
                    ScrollAfterTyping();
                }

                break;
        }
        _shownChars = base.Text.Length - FirstChar + 1;
        _cursorPosition = Math.Max(_cursorPosition, 0);
        _cursorShown = true;
        _blinkCount = 0;
        IsDrawn = false;
        key = RaiseKeyDown(key, shift);
        RaiseChange();
        return key;
    }
}

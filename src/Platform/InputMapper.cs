using Aow.Game.Host;
using Aow.Rtl;
using KeyCode = Aow.Game.UI.Controls.VirtualKey;

namespace Aow.Platform;

public enum PointerSource
{
    Mouse,
    Finger,
    Pen,
}

/// <summary>SDL keycodes and USB scancodes translated to the VCL event vocabulary.</summary>
public sealed class InputMapper
{
    private const int AndroidBackScancode = 282;
    private const byte RightButton = 3;

    private int _modifiers;
    private bool _inside;
    private (byte Button, ulong Time, float X, float Y)? _firstPress;
    private byte _doubleButton;
    private float _wheelY;

    internal bool PenRightHeld { get; private set; }
    internal bool MouseRightHeld { get; private set; }
    internal bool FingerRightHeld { get; private set; }

    private (int X, int Y)? _squeezePoint;

    public void Reset()
    {
        _modifiers = 0;
        ButtonState = 0;
        _firstPress = null;
        _doubleButton = 0;
        _inside = false;
        _wheelY = 0;
        PenRightHeld = false;
        MouseRightHeld = false;
        FingerRightHeld = false;
        _squeezePoint = null;
    }

    public void SetModifiers(int modifiers) => _modifiers = modifiers;

    internal uint ButtonState { get; private set; }

    internal bool ShiftHeld => (_modifiers & 0b11) != 0;

    internal bool RightButtonHeld => (ButtonState & 0b100) != 0;

    internal static bool IsCommandV(int keycode, int scancode, int modifiers, bool macOS)
        => macOS && VirtualKey(keycode, scancode) == 'V' && (modifiers & 0b1100_0000_0000) != 0;

    /// <summary>The Command key of an Apple keyboard is for the system and its menus. A key with it is not a key of the game.</summary>
    internal bool HasCommandKey { get; init; } = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS();

    /// <summary>The menu of the game has Command+V, so the key does not paste a second time.</summary>
    internal bool MenuPastes { get; set; }

    private bool IsCommandHeld => HasCommandKey && (_modifiers & 0b1100_0000_0000) != 0;

    private ShiftStates Shift(bool twice = false)
    {
        ShiftStates state = default;
        if (ShiftHeld)
        {
            state |= ShiftStates.Shift;
        }

        if ((_modifiers & 0b1100_0000) != 0)
        {
            state |= ShiftStates.Control;
        }

        if ((_modifiers & 0b11_0000_0000) != 0)
        {
            state |= ShiftStates.Alt;
        }

        if ((ButtonState & 1) != 0)
        {
            state |= ShiftStates.Left;
        }

        if ((ButtonState & 0b100) != 0)
        {
            state |= ShiftStates.Right;
        }

        return twice ? state | ShiftStates.Double : state;
    }

    public void Motion(float x, float y, uint state, DisplayViewport viewport, IDisplayEvents sink, PointerSource source = PointerSource.Mouse)
    {
        if (source == PointerSource.Mouse)
        {
            MouseRightHeld = (state & 0b100) != 0;
        }
        else if (source == PointerSource.Finger)
        {
            FingerRightHeld = (state & 0b100) != 0;
        }

        ButtonState = (state & 0b101) | ((PenRightHeld || MouseRightHeld || FingerRightHeld) ? 0b100u : 0u);
        (int mappedX, int mappedY, bool inside) = viewport.Map(x, y);
        bool wasInside = _inside;
        _inside = inside;
        if (inside)
        {
            sink.MouseMove(Shift(), mappedX, mappedY);
        }
        else if (wasInside)
        {
            sink.MouseMove(default, -1, -1);
        }
    }

    public void Leave(IDisplayEvents sink)
    {
        bool wasInside = _inside;
        _inside = false;
        if (wasInside)
        {
            sink.MouseMove(default, -1, -1);
        }
    }

    /// <summary>Forgets the mouse that disappeared without sending a release. No button event is synthesized.</summary>
    public void MouseRemoved()
    {
        MouseRightHeld = false;
        if (!PenRightHeld && !FingerRightHeld)
        {
            ButtonState &= ~0b100u;
        }
    }

    /// <summary>Releases what the mouse or a finger holds, for a window that loses the focus. The real release
    /// goes elsewhere or never comes. The point is outside the image, so nothing is clicked.</summary>
    public void ReleaseButtons(IDisplayEvents sink)
    {
        PenRightHeld = false;
        MouseRightHeld = false;
        FingerRightHeld = false;
        _squeezePoint = null;
        foreach ((uint mask, MouseButton button) in ((uint, MouseButton)[])[(1, MouseButton.Left), (4, MouseButton.Right)])
        {
            if ((ButtonState & mask) != 0)
            {
                ButtonState &= ~mask;
                sink.MouseUp(button, shift: Shift(), x: -1, y: -1);
            }
        }
    }

    // The wheel for lists, texts and pages. WheelScroll sends the turns here that do not move the map.
    // Positive y is away from the user, or the other way where the player set natural scrolling.
    // Fractional y accumulates until it makes a whole step. A roll whose sign differs from the
    // remainder clears the remainder first. A point outside the output is ignored and does not add
    // to the remainder.
    public void Wheel(float y, float x, float yPosition, DisplayViewport viewport, IDisplayEvents sink)
    {
        (int mappedX, int mappedY, bool inside) = viewport.Map(x, yPosition);
        if (!inside)
        {
            return;
        }

        if (y != 0 && _wheelY != 0 && Math.Sign(y) != Math.Sign(_wheelY))
        {
            _wheelY = 0;
        }

        _wheelY += y;
        int steps = (int)Math.Truncate(_wheelY);
        _wheelY -= steps;
        if (steps != 0)
        {
            sink.MouseWheel(steps, shift: Shift(), mappedX, mappedY);
        }
    }

    // The finger has already matched the taps. A drag press must not form a double click with a tap.
    internal void FingerPress(byte button, float x, float y, DisplayViewport viewport, IDisplayEvents sink, bool tap = false, bool twice = false)
    {
        if (button == RightButton && (PenRightHeld || MouseRightHeld))
        {
            FingerRightHeld = true;
            return;
        }

        if (button == RightButton)
        {
            FingerRightHeld = true;
        }

        _firstPress = null;
        ButtonState |= 1u << (button - 1);
        (int mappedX, int mappedY, bool inside) = viewport.Map(x, y);
        ShiftStates gesture = tap ? ShiftStates.Finger | ShiftStates.Tap : ShiftStates.Finger;
        Press(button, twice: twice && inside, gesture: gesture, mappedX, mappedY, sink: sink);
    }

    public void Button(byte button, bool down, ulong milliseconds, float x, float y, DisplayViewport viewport, IDisplayEvents sink, bool finger = false)
    {
        if (button is not (1 or 3))
        {
            return;
        }

        if (button == RightButton)
        {
            if (down)
            {
                bool otherHeld = finger ? PenRightHeld || MouseRightHeld : PenRightHeld || FingerRightHeld;
                if (finger)
                {
                    FingerRightHeld = true;
                }
                else
                {
                    MouseRightHeld = true;
                }

                if (otherHeld)
                {
                    return;
                }
            }
            else
            {
                if (finger)
                {
                    FingerRightHeld = false;
                    if (PenRightHeld || MouseRightHeld)
                    {
                        return;
                    }
                }
                else
                {
                    MouseRightHeld = false;
                    if (PenRightHeld || FingerRightHeld)
                    {
                        return;
                    }
                }
            }
        }

        uint mask = 1u << (button - 1);
        ButtonState = down ? ButtonState | mask : ButtonState & ~mask;
        (int mappedX, int mappedY, bool inside) = viewport.Map(x, y);
        if (!down)
        {
            bool repeated = _doubleButton == button;
            if (repeated)
            {
                _doubleButton = 0;
            }

            sink.MouseUp(button == 1 ? MouseButton.Left : MouseButton.Right, shift: Shift(repeated), x: mappedX, y: mappedY);
            return;
        }
        bool twice = inside && _firstPress is { } first && first.Button == button && milliseconds >= first.Time && milliseconds - first.Time <= 500
            && Math.Abs(x - first.X) <= 4 && Math.Abs(y - first.Y) <= 4;
        _firstPress = inside && !twice ? (button, milliseconds, x, y) : null;
        Press(button, twice: twice, gesture: ShiftStates.None, mappedX, mappedY, sink: sink);
    }

    internal bool PenButton(bool down, int x, int y, IDisplayEvents sink)
    {
        if (down)
        {
            _squeezePoint = (x, y);
            PenRightHeld = true;
            if (RightButtonHeld)
            {
                return true;
            }

            ButtonState |= 0b100;
            sink.MouseDown(MouseButton.Right, shift: Shift(), x, y);
            return true;
        }

        if (!PenRightHeld)
        {
            return false;
        }

        PenRightHeld = false;
        if (MouseRightHeld || FingerRightHeld)
        {
            return true;
        }

        ButtonState &= ~0b100u;
        (int upX, int upY) = _squeezePoint ?? (-1, -1);
        _squeezePoint = null;
        sink.MouseUp(MouseButton.Right, shift: Shift(), x: upX, y: upY);
        return true;
    }

    private void Press(byte button, bool twice, ShiftStates gesture, int x, int y, IDisplayEvents sink)
    {
        _doubleButton = twice ? button : (byte)0;
        try
        {
            if (twice)
            {
                sink.DoubleClick();
            }
        }
        finally
        {
            sink.MouseDown(button == 1 ? MouseButton.Left : MouseButton.Right, shift: Shift(twice) | gesture, x, y);
        }
    }

    public void Key(int keycode, int scancode, int keyModifiers, bool down, bool repeat, IDisplayEvents sink)
    {
        _modifiers = keyModifiers;
        // The Android Back button or gesture closes a window, as Escape does. The mapping stays a
        // number. This is the one cast onto the key the windows read.
        KeyCode key = scancode == AndroidBackScancode && OperatingSystem.IsAndroid()
            ? KeyCode.Escape
            : (KeyCode)VirtualKey(keycode, scancode);
        bool repeatedAltEnter = down && repeat && key == KeyCode.Enter && Shift().Contains(ShiftStates.Alt);
        if (key == 0 || repeatedAltEnter)
        {
            return;
        }

        if (!down)
        {
            sink.KeyUp(key, shift: Shift());
            return;
        }
        ShiftStates shift = Shift();
        if (IsCommandHeld)
        {
            if (MenuPastes || !IsCommandV(keycode, scancode, _modifiers, macOS: HasCommandKey))
            {
                return;
            }

            shift |= ShiftStates.Control;
        }

        sink.KeyDown(key, shift);
        byte character = (ushort)key switch
        {
            (ushort)KeyCode.Enter => Cp1252.Byte('\r'),
            (ushort)KeyCode.Back => Cp1252.Byte('\b'),
            (ushort)KeyCode.Escape => Cp1252.Byte('\x1b'),
            (ushort)KeyCode.Tab => Cp1252.Byte('\t'),
            _ => 0,
        };
        if (character != 0)
        {
            sink.KeyPress(character);
        }
    }

    public static void Text(string text, IDisplayEvents sink)
    {
        // Only a char with a code page 1252 byte reaches the game, as that byte (strings.md 2.3).
        foreach (char character in text)
        {
            if (Cp1252.IsMapped(character) && Cp1252.Byte(character) >= 32)
            {
                sink.KeyPress(Cp1252.Byte(character));
            }
        }
    }

    public static ushort VirtualKey(int keycode, int scancode)
    {
        if (keycode is >= 'a' and <= 'z')
        {
            return (ushort)(keycode - 32);
        }

        if (keycode is (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
        {
            return (ushort)keycode;
        }
        if (scancode is >= 4 and <= 29)
        {
            return (ushort)('A' + scancode - 4);
        }
        if (scancode is >= 30 and <= 39)
        {
            return (ushort)(scancode == 39 ? '0' : '1' + scancode - 30);
        }
        // SDL scancodes use the USB HID keyboard usage page, independent of layout.
        return scancode is >= 58 and <= 69
            ? (ushort)(0x70 + scancode - 58)
            : scancode is >= 104 and <= 115
            ? (ushort)(0x7C + scancode - 104)
            : scancode is >= 89 and <= 97
            ? (ushort)(0x61 + scancode - 89)
            : (ushort)(scancode switch
            {
                40 or 88 => 0x0D,
                41 => 0x1B,
                42 => 0x08,
                43 => 0x09,
                44 => 0x20,
                45 => 0xBD,
                46 => 0xBB,
                47 => 0xDB,
                48 => 0xDD,
                49 or 50 => 0xDC,
                51 => 0xBA,
                52 => 0xDE,
                53 => 0xC0,
                54 => 0xBC,
                55 => 0xBE,
                56 => 0xBF,
                57 => 0x14,
                70 => 0x2C,
                71 => 0x91,
                72 => 0x13,
                73 => 0x2D,
                74 => 0x24,
                75 => 0x21,
                76 => 0x2E,
                77 => 0x23,
                78 => 0x22,
                79 => 0x27,
                80 => 0x25,
                81 => 0x28,
                82 => 0x26,
                83 => 0x90,
                84 => 0x6F,
                85 => 0x6A,
                86 => 0x6D,
                87 => 0x6B,
                98 => 0x60,
                99 => 0x6E,
                100 or 135 => 0xE2,
                101 or 118 => 0x5D,
                103 or 134 => 0x92,
                116 => 0x2B,
                117 => 0x2F,
                119 => 0x29,
                127 => 0xAD,
                128 => 0xAF,
                129 => 0xAE,
                133 or 159 => 0x6C,
                136 or 144 or 146 => 0x15,
                137 => 0xDC,
                138 => 0x1C,
                139 => 0x1D,
                145 => 0x19,
                147 or 148 => 0xF0,
                153 => 0xF9,
                154 => 0x2C,
                155 => 0x03,
                156 or 162 or 216 => 0x0C,
                157 => 0x21,
                158 => 0x0D,
                163 => 0xF7,
                164 => 0xF8,
                186 => 0x09,
                187 => 0x08,
                224 or 228 => 0x11,
                225 or 229 => 0x10,
                226 or 230 => 0x12,
                227 => 0x5B,
                231 => 0x5C,
                258 => 0x5F,
                262 or 263 or 271 => 0xB3,
                267 => 0xB0,
                268 => 0xB1,
                269 => 0xB2,
                272 => 0xB5,
                280 => 0xAA,
                281 => 0xAC,
                282 => 0xA6,
                283 => 0xA7,
                284 => 0xA9,
                285 => 0xA8,
                286 => 0xAB,
                _ => 0
            });
    }
}

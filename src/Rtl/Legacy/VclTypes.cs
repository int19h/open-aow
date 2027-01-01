namespace Aow.Rtl;

public enum EditCharCase : byte { Normal, UpperCase, LowerCase }

public enum MouseButton : byte { Left, Right, Middle }

[Flags]
public enum ShiftStates : ushort
{
    None = 0,
    Shift = 1 << 0,
    Alt = 1 << 1,
    Control = 1 << 2,
    Left = 1 << 3,
    Right = 1 << 4,
    Middle = 1 << 5,
    Double = 1 << 6,
    // Only on the press sent when a finger lifts after a tap.
    Tap = 1 << 7,
    // On every press from a finger, including the right button of a hold.
    Finger = 1 << 8,
}

public enum ConnectionType : byte { None, Unknown, TCP, IPX, Modem, Serial }

public enum WindowState : byte { Normal, Minimized, Maximized }

namespace Aow.Game.UI.Controls;

/// <summary>Windows virtual-key codes, with the .NET key names. The value is the code the original
/// VCL key event carried. The members are the codes this program reads as keys.</summary>
public enum VirtualKey : ushort
{
    Back = 8,
    Tab = 9,
    Enter = 13,
    Escape = 27,
    Space = 32,
    PageUp = 33,
    PageDown = 34,
    End = 35,
    Home = 36,
    Left = 37,
    Up = 38,
    Right = 39,
    Down = 40,
    Delete = 46,
    D0 = 48,
    D1 = 49,
    D2 = 50,
    D3 = 51,
    D4 = 52,
    D5 = 53,
    D6 = 54,
    D7 = 55,
    D8 = 56,
    D9 = 57,
    A = 65,
    C = 67,
    D = 68,
    E = 69,
    F = 70,
    G = 71,
    H = 72,
    I = 73,
    L = 76,
    M = 77,
    N = 78,
    O = 79,
    P = 80,
    R = 82,
    S = 83,
    T = 84,
    V = 86,
    F1 = 112,
    F3 = 114,
    F4 = 115,
    F5 = 116,
    F6 = 117,
    F7 = 118,
    F8 = 119,
    F11 = 122,
    F12 = 123,
    Oemcomma = 0xBC,
    OemPeriod = 0xBE,
}

/// <summary>What a key asks of a window.</summary>
internal static class VirtualKeyMeanings
{
    extension(VirtualKey key)
    {
        /// <summary>
        /// The key ends something that the player only looks at: a report of an event, or the intro. The other windows
        /// take Escape without Space.
        /// </summary>
        public bool DismissesReport => key is VirtualKey.Escape or VirtualKey.Space;
    }
}

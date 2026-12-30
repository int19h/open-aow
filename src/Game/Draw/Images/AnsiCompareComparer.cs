using Aow.Rtl;

namespace Aow.Game.Draw.Images;

// AnsiCompareStr equality. The soft hyphen matches NUL and U+02C6 matches ^.
internal sealed class AnsiCompareComparer : IEqualityComparer<string>
{
    internal static AnsiCompareComparer Instance { get; } = new();

    private const byte SoftHyphen = 173;
    private const byte Circumflex = 136;
    private const byte Caret = 94;

    private AnsiCompareComparer()
    {
    }

    public bool Equals(string? x, string? y) => DelphiTextCompare.AnsiCompareStr(x, y) == 0;

    public int GetHashCode(string value)
    {
        HashCode hash = new();
        if (value is null)
        {
            return hash.ToHashCode();
        }

        for (int index = 0; index < value.Length; index++)
        {
            hash.Add(Collation(value[index]));
        }

        return hash.ToHashCode();
    }

    private static int Collation(char character)
    {
        if (!Cp1252.IsMapped(character))
        {
            return Cp1252.Key(character);
        }

        byte mapped = Cp1252.Byte(character);
        // The soft hyphen sorts as NUL. Byte 136 is U+02C6 and sorts as ^.
        return mapped == SoftHyphen ? 0 : mapped == Circumflex ? Caret : mapped;
    }
}

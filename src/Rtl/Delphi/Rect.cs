namespace Aow.Rtl;

// A rectangle (Delphi TRect). RectImage is its stored record.
public struct Rect(int left, int top, int right, int bottom)
{
    public int Left { get; set; } = left;
    public int Top { get; set; } = top;
    public int Right { get; set; } = right;
    public int Bottom { get; set; } = bottom;

    /// <summary>The common part of two rectangles, and null when there is none.</summary>
    public readonly Rect? Intersect(in Rect other)
    {
        Rect intersection = new() { Left = Math.Max(Left, other.Left), Top = Math.Max(Top, other.Top), Right = Math.Min(Right, other.Right), Bottom = Math.Min(Bottom, other.Bottom) };
        return intersection.Right > intersection.Left && intersection.Bottom > intersection.Top ? intersection : null;
    }

    /// <summary>The smallest rectangle around both. An empty rectangle adds nothing, and two empty ones give the
    /// default rectangle.</summary>
    public readonly Rect Union(in Rect right)
    {
        bool isNonempty = Right > Left && Bottom > Top, isOtherNonempty = right.Right > right.Left && right.Bottom > right.Top;
        return !isNonempty ? isOtherNonempty ? right : default : !isOtherNonempty ? this : new Rect { Left = Math.Min(Left, right.Left), Top = Math.Min(Top, right.Top), Right = Math.Max(Right, right.Right), Bottom = Math.Max(Bottom, right.Bottom) };
    }
}

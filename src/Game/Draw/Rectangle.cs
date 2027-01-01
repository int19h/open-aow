// Translated from GFXE.pas.
using Aow.Rtl;

namespace Aow.Game.Draw;

// Bounds
public sealed record class Rectangle
{
    public Rect Bounds { get; }

    // GFXE.pas:2432
    public Rectangle(int left, int top, int right, int bottom) => Bounds = new Rect(left, top, right, bottom);

    // GFXE.pas:2440
    public Rectangle(in Rect bounds) => Bounds = bounds;

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("Rectangle does not support identity hashing on the game thread (issue 417).");
}

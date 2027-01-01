// Translated from GFXE.pas.
using Aow.Rtl;

namespace Aow.Game.Draw;

// Bounds
public sealed class Rectangle
{
    public Rect Bounds { get; }

    // GFXE.pas:2432
    public Rectangle(int left, int top, int right, int bottom) => Bounds = new Rect(left, top, right, bottom);

    // GFXE.pas:2440
    public Rectangle(in Rect bounds) => Bounds = bounds;
}

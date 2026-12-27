// Translated from GFXE.pas.
using Aow.Rtl;

namespace Aow.Game.Draw;

// a TList of TRectangle, owning them
public sealed class RectangleList : DelphiList<Rectangle>
{
    // GFXE.pas:2458
    internal Rectangle? GetRectangle(int index) => List[index];

    public sealed class RectanglesAccessor(RectangleList target)
    {
        public Rectangle? this[int index] => target.GetRectangle(index);
    }

    public RectanglesAccessor Rectangles => new(this);
}

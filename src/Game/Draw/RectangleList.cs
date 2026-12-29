// Translated from GFXE.pas.
using Aow.Rtl;

namespace Aow.Game.Draw;

// a TList of TRectangle, owning them
public sealed class RectangleList : DelphiList<Rectangle>
{
    public sealed class RectanglesAccessor(RectangleList target)
    {
        public Rectangle? this[int index] => target[index];
    }

    public RectanglesAccessor Rectangles => new(this);
}

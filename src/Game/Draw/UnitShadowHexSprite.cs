// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.World;

namespace Aow.Game.Draw;

// UnitHexSprite
public sealed class UnitShadowHexSprite(CustomNode? owner) : HexSprite(owner)
{
    // The unit sprite that makes the shadow sets it.
    public UnitHexSprite UnitHexSprite { get; init; } = null!;

    // UnitHS.PAS:153
    public override int GetShowPriority()
        => (UnitHexSprite.GetShowPriority() & MapObject.ShowPriorityPixelMask) + ((MapObject.StructureSpriteLevel - 1) << MapObject.ShowPriorityLevelShift);

    // UnitHS.PAS:157
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => UnitHexSprite.ShowShadow(pixelXSurface, pixelYSurface, lockedSurface);
}

// Translated from CombatILTer.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;
using Aow.Game.World.Terrain;

namespace Aow.Game.Draw;

public sealed class CombatImageLibraryTerrainShadow(CustomNode? owner) : HexSprite(owner)
{
    // The terrain that makes the shadow sets it.
    public CombatImageLibraryTerrain Terrain { get; init; } = null!;

    // CombatILTer.pas:84. The same under-structure band as a combat obstacle shadow, subtracted from the masked pixel field.
    public override int GetShowPriority() => (Terrain.GetShowPriority() & MapObject.ShowPriorityPixelMask) - ((MapObject.StructureSpriteLevel - 1) << MapObject.ShowPriorityLevelShift);

    // CombatILTer.pas:96
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => Terrain.ShowShadow(pixelXSurface, pixelYSurface, lockedSurface);
}

// Translated from CombatTerrain.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;
using Aow.Game.World.Hexes;

namespace Aow.Game.Draw;

public sealed class CombatTerrainShadow(CustomNode? owner) : HexSprite(owner)
{
    // The terrain that makes the shadow sets it.
    public CombatTerrain Terrain { get; init; } = null!;

    // CombatTerrain.pas:74. The shadow sits two sprite levels under the masked pixel field.
    public override int GetShowPriority() => (Terrain.GetShowPriority() & MapObject.ShowPriorityPixelMask) - (MapObject.TerrainShadowLevelDrop << MapObject.ShowPriorityLevelShift);

    // CombatTerrain.pas:77
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => Terrain.ShowShadow(pixelXSurface, pixelYSurface, lockedSurface);
}

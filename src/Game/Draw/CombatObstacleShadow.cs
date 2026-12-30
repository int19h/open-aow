// Translated from CombatObstacle.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;

namespace Aow.Game.Draw;

public sealed class CombatObstacleShadow(CustomNode? owner) : HexSprite(owner)
{
    // The obstacle that makes the shadow sets it.
    public CombatObstacle Obstacle { get; init; } = null!;

    // CombatObstacle.pas:76. The shadow sits one level under structures, subtracted from the masked pixel field.
    public override int GetShowPriority() => (Obstacle.GetShowPriority() & MapObject.ShowPriorityPixelMask) - ((MapObject.StructureSpriteLevel - 1) << MapObject.ShowPriorityLevelShift);

    // CombatObstacle.pas:79
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => Obstacle.ShowShadow(pixelXSurface, pixelYSurface, lockedSurface);
}

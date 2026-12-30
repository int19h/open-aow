// Translated from CombatObstacle.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;

namespace Aow.Game.Draw;

public sealed class CombatObstacleOverlay(CustomNode? owner) : HexSprite(owner)
{
    // The obstacle that makes the overlay sets it.
    public CombatObstacle Obstacle { get; init; } = null!;

    // The overlay keeps the masked field and draws this many rows higher. CombatObstacle.pas:86 adds $60000.
    private const int OverlayRowRaise = 48;

    // CombatObstacle.pas:86
    public override int GetShowPriority() => (Obstacle.GetShowPriority() & MapObject.ShowPriorityPixelMask) + (OverlayRowRaise << MapObject.ShowPriorityRowShift);

    // CombatObstacle.pas:89
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => Obstacle.ShowOverlay(pixelXSurface, pixelYSurface, lockedSurface);
}

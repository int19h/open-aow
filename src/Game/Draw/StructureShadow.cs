// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;

namespace Aow.Game.Draw;

// connected/visible flags, structure
public sealed class StructureShadow(CustomNode? owner) : HexSprite(owner)
{
    public StructureShadowStatuses ShadowStatus { get; private set; }

    // The shadow keeps the parent's row and column and draws at this sprite level. Structur.PAS:997 adds $30000000.
    private const int ShadowSpriteLevel = 12;

    // The structure that makes the shadow sets it.
    public Structure Structure { get; init; } = null!;

    // Structur.PAS:934
    public override void Dispose()
    {
        if (ShadowStatus.Contains(StructureShadowStatuses.Visible))
        {
            // The map can be gone before the shadow goes.
            _ = FindEngine()?.StrategicMapOrNull?.StaticVisibleHexSprite.RemoveChild(this);
        }

        base.Dispose();
    }

    // Structur.PAS:946
    public override bool Visible
    {
        get => ShadowStatus.Contains(StructureShadowStatuses.Visible);
        // Structur.PAS:940
        set => ShadowStatus = value
            ? ShadowStatus | StructureShadowStatuses.Visible
            : ShadowStatus & ~StructureShadowStatuses.Visible;
    }

    // Structur.PAS:997
    public override int GetShowPriority() => (Structure.GetShowPriority() & MapObject.ShowPriorityPixelMask) + (ShadowSpriteLevel << MapObject.ShowPriorityLevelShift);

    // Structur.PAS:951
    public override void Connect()
    {
        if (!ShadowStatus.Contains(StructureShadowStatuses.Connected))
        {
            ShadowStatus |= StructureShadowStatuses.Connected;
            int count = Structure.TerrainCount;
            MapLevel level = Structure.Owner.Owner;
            HexNumberWalkData walk = new(Structure.StoredHexX, Structure.StoredHexY, radius: 0);
            while (walk.HexNumber < count)
            {
                if (Structure.Covers(walk.HexNumber) && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    _ = level.GetField(walk.X, walk.Y).AddHexSprite(this, walk.HexNumber);
                }

                walk.Advance();
            }
        }
    }

    // Structur.PAS:973
    public override void Disconnect()
    {
        if (ShadowStatus.Contains(StructureShadowStatuses.Connected))
        {
            int count = Structure.TerrainCount;
            ShadowStatus &= ~StructureShadowStatuses.Connected;
            MapLevel level = Structure.Owner.Owner;
            HexNumberWalkData walk = new(Structure.StoredHexX, Structure.StoredHexY, radius: 0);
            while (walk.HexNumber < count)
            {
                if (Structure.Covers(walk.HexNumber) && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    _ = level.GetField(walk.X, walk.Y).RemoveHexSprite(this);
                }

                walk.Advance();
            }
        }
    }

    // Structur.PAS:1000
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface) => Structure.ShowShadow(pixelXSurface, pixelYSurface, lockedSurface);
}

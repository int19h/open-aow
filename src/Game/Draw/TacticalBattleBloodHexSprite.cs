// Translated from AoWTC.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.World;
using Aow.Game.World.Map;

namespace Aow.Game.Draw;

// Frame. OffsetX. OffsetY
public sealed class TacticalBattleBloodHexSprite(CustomNode owner) : SingleHexSprite(owner)
{
    public new const int ClassId = 2_228_487;

    public int Frame { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }

    // AoWTC.pas:6393
    public override int Level => MapObject.StructureSpriteLevel;

    // AoWTC.pas:6398
    public override int GetShowPriority()
    {
        int rowPriority = TacticalArithmetic.Add(OffsetY << MapObject.ShowPriorityRowShift, right: MapObject.StructureSpriteLevel << MapObject.ShowPriorityLevelShift, procedure: "TCBloodHS.GetShowPriority");
        int priority = TacticalArithmetic.Add(rowPriority, right: OffsetX, procedure: "TCBloodHS.GetShowPriority");
        return priority;
    }

    // AoWTC.pas:6403
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        ImageSequence? sequence = Engine.GamePack.ImageSequences.ItemOrNull(4);
        (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        if (sequence is not null)
        {
            int frame = sequence.GetUnloopedFrameIndex(Frame);
            int surfaceY = TacticalArithmetic.Subtract(y, right: pixelYSurface, procedure: "TCBloodHS.Show");
            int imageY = TacticalArithmetic.Add(surfaceY, right: OffsetY, procedure: "TCBloodHS.Show");
            int surfaceX = TacticalArithmetic.Subtract(x, right: pixelXSurface, procedure: "TCBloodHS.Show");
            int imageX = TacticalArithmetic.Add(surfaceX, right: OffsetX, procedure: "TCBloodHS.Show");
            ImageDraw.Required(sequence.ImageLibrary, index: frame).ShowClipped(imageX, imageY, lockedSurface);
        }
    }
}

// Translated from AoWTC.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.World;
using Aow.Game.World.Map;

namespace Aow.Game.Draw;

// Inherited single-hexagon sprite layout
public sealed class TacticalBattleOozeHexSprite(CustomNode? owner) : SingleHexSprite(owner)
{

    // AoWTC.pas:4092
    public new const int ClassId = 2_228_489;

    // AoWTC.pas:4097
    public override FootprintCell<OverlayType> GetOverlay(int hexNumber) => OverlayType.Ooze;

    // AoWTC.pas:4121
    public override int Level => MapObject.StructureSpriteLevel;

    // AoWTC.pas:4126
    public override int GetShowPriority() => MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: HexY, column: HexX);

    // AoWTC.pas:4102
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        int surfaceX = TacticalArithmetic.Subtract(x, right: pixelXSurface, procedure: "TCOozeHS.Show");
        int imageX = TacticalArithmetic.Subtract(surfaceX, right: 16, procedure: "TCOozeHS.Show");
        pixelXSurface = imageX;
        int raisedY = TacticalArithmetic.Subtract(y, right: 48, procedure: "TCOozeHS.Show");
        int imageY = TacticalArithmetic.Subtract(raisedY, right: pixelYSurface, procedure: "TCOozeHS.Show");
        pixelYSurface = imageY;
        GameEngine engine = Engine;
        ImageSequence? sequence = Owner.TerrainNumber switch
        {
            (sbyte)TerrainType.Snow or (sbyte)TerrainType.Ice or (sbyte)TerrainType.UndergroundIce => engine.GamePack.ImageSequences.ItemOrNull(26),
            (sbyte)TerrainType.Dirt => engine.GamePack.ImageSequences.ItemOrNull(27),
            _ => engine.GamePack.ImageSequences.ItemOrNull(25),
        };
        while (sequence is not null)
        {
            int frame = sequence.GetUnloopedFrameIndex(FrameFixtureInputs.PhaseModulo(divisor: sequence.TotalSequenceFrames, instance: this));
            if (frame != -1)
            {
                ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(pixelXSurface, pixelYSurface, lockedSurface);
            }

            sequence = sequence.Next;
        }
    }

    // AoWTC.pas:4131
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        Owner.UpdateTerrain();
        return result;
    }
}

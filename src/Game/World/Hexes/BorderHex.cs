// Translated from BorderHx.pas and AoWHex.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.World.Map;
namespace Aow.Game.World.Hexes;

// { The BorderHx unit of HSEPack.dpl: the border hexagon (TBorderHexagon, ClassID $20557) drawn at
//   level 11 over the map edge; it also adds itself to the hexagon above (HN 1) of its map field.
//   TBorderHexagonResource has ClassID $20558. }
public class BorderHex(CustomNode? owner) : AbstractBorderHexagon(owner)
{
    // The border hexagon draws at this level over the map edge. BorderHx.pas line 79 and the show priority.
    private const int ShowLevel = 11;

    // BorderHx.pas:59
    public new const int ClassId = 132_439;

    // BorderHx.pas:39
    public override void SetOwner(CustomNode? owner)
    {
        if (owner != Owner)
        {
            MapField? oldField = OwnerOrNull;
            if (oldField is not null && oldField.HexY != 0)
            {
                _ = oldField.Owner.GetField(oldField.HexX, Owner.HexY - 1).RemoveChild(this);
            }

            base.SetOwner(owner);
            MapField? newField = OwnerOrNull;
            if (newField is not null && newField.HexY != 0)
            {
                _ = newField.Owner.GetField(newField.HexX, Owner.HexY - 1).AddHexSprite(this, hexNumber: 1);
            }
        }
        else
        {
            base.SetOwner(owner);
        }
    }

    // BorderHx.pas:64
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        ImageDraw.Required(((MapObject)this).Resource.ImageLibrary, index: 0).Show(pixelX - pixelXSurface - HexGeometry.PixelOrigin, pixelY - pixelYSurface, lockedSurface);
    }

    // BorderHx.pas:72
    public override bool CanSelect(int pixelX, int pixelY) => false;

    // BorderHx.pas:77
    public override int Level => ShowLevel;

    // BorderHx.pas:82. The extra 8 is the sort point of this picture. The hex pixel already holds the origin.
    public override int GetShowPriority()
    {
        int pixelX = (Owner.HexX * HexGeometry.ColumnPixels) + HexGeometry.PixelOrigin;
        int pixelY = ((Owner.HexX & 1) * (HexGeometry.RowPixels / 2)) + (Owner.HexY * HexGeometry.RowPixels);
        return PackShowPriority(ShowLevel, row: pixelY + HexGeometry.RowPixels, column: pixelX) + 8;
    }

    // BorderHx.pas:95
    public override bool CanChangeTerrain(in HexSpriteSenderInfo info) => info.HexNumber != 0;

    public new class Resource(CustomNode? owner) : AbstractBorderHexagon.Resource(owner)
    {
        public new const int ClassId = 132_440;

        // BorderHx.pas:112
        public override int ResourceUserClassId() => BorderHex.ClassId;

        // BorderHx.pas:107
        public override string ResourceEditName() => "Border Hexagon";
    }

    // AoWHex.pas:261
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (info.HexNumber == 0 && FindEngine()?.StrategicMapOrNull is { Day: 0 })
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags & ~MapField.ExploredFlags;
        }
    }
}

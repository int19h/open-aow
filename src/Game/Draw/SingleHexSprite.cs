// Translated from HSEngine.pas.
using Aow.Engine.Nodes;

using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Draw;

// a sprite on one hexagon. _status: bit 1 visible, 2 edit mode, 4 selected, 8 activated (a
// Byte: the original sets the bits with or/and, which a set with Include does not give)
public class SingleHexSprite(CustomNode? owner) : HexSprite(owner)
{
    private int _status;

    // HXSPRITE.PAS line 690. Bit 3 means activated on this sprite. A unit uses that bit for a paused move.
    private const int ActivatedFlag = 0b1000;

    // HXSPRITE.PAS line 696 clears the activated flag and leaves the rest of the status byte.
    private const int ActivatedClear = 0b1111_0111;

    // HXSPRITE.PAS:646
    public override bool Visible
    {
        get => (_status & SpriteVisibleFlag) != 0;
        // HXSPRITE.PAS:640
        set => _status = value ? _status | SpriteVisibleFlag : _status & SpriteVisibleClear;
    }

    // HXSPRITE.PAS:683
    public override bool IsSelected => (_status & SpriteSelectedFlag) != 0;

    // HXSPRITE.PAS:660
    public override bool EditMode
    {
        get => (_status & SpriteEditModeFlag) != 0;
        // HXSPRITE.PAS:665
        set => _status = value ? _status | SpriteEditModeFlag : _status & SpriteEditModeClear;
    }

    // HXSPRITE.PAS:718 adds one hex row, then 16 columns. IsoHex.pas:179 adds the pixel origin instead of those 16 columns.
    public override int GetShowPriority()
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        return (Level << MapObject.ShowPriorityLevelShift) + ((pixelY + HexGeometry.RowPixels) << MapObject.ShowPriorityRowShift) + pixelX + MapObject.ShowPriorityColumnInset;
    }

    // HXSPRITE.PAS:704
    public override void Connect()
    {
    }

    // HXSPRITE.PAS:708
    public override void Disconnect() => SetOwner(null);

    // HXSPRITE.PAS:749
    public override bool Place(MapContainer map, int pixelX, int pixelY, int hexLevel)
    {
        (int hexX, int hexY) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
        return PlaceHex(map, hexX.TruncateToSByte(), hexY.TruncateToSByte(), hexLevel.TruncateToSByte());
    }

    // HXSPRITE.PAS:721
    public override void Remove()
    {
        if (OwnerOrNull is not null)
        {
            MapField mapField = Owner;
            RemoveFromMap();
            if (Visible)
            {
                if (Level <= MapField.StaticSpriteLevel)
                {
                    _ = mapField.Owner.MapContainer.Map.StaticVisibleHexSprite.RemoveChild(this);
                    mapField.Owner.MapContainer.Map.StaticSceneInvalid = true;
                }
                else
                {
                    _ = mapField.Owner.MapContainer.Map.DynamicVisibleHexSprite.RemoveChild(this);
                }
            }

            Visible = false;
        }
    }

    // HXSPRITE.PAS:688
    public override void Activate() => _status |= ActivatedFlag;

    // HXSPRITE.PAS:693
    public override void Deactivate()
    {
        base.Deactivate();
        _status &= ActivatedClear;
    }

    // HXSPRITE.PAS:651
    public override void MakeVisible(VisibilityList visibilityList)
    {
        if ((_status & SpriteVisibleFlag) == 0)
        {
            _status |= SpriteVisibleFlag;
            _ = visibilityList.AddSortChild(this, sortValue: GetShowPriority());
        }
    }

    // HXSPRITE.PAS:671
    public override void Select()
    {
        base.Select();
        _status |= SpriteSelectedFlag;
    }

    // HXSPRITE.PAS:677
    public override void Unselect()
    {
        base.Unselect();
        _status &= SpriteSelectedClear;
    }

    // HXSPRITE.PAS:743
    public virtual bool CanPlace(MapContainer map, int hexX, int hexY, int hexLevel) => hexX >= 0 && hexY >= 0 && hexLevel >= 0 && hexX < map.Width && hexY < map.Height && hexLevel < map.LevelCount;

    // HXSPRITE.PAS:757
    public virtual bool PlaceHex(MapContainer map, int hexX, int hexY, int hexLevel)
    {
        if (EditMode || CanPlace(map, hexX, hexY, hexLevel))
        {
            Remove();
            SetOwner(map.GetField(hexX, hexY, hexLevel));
            return PlaceOnMap();
        }
        else
        {
            return false;
        }
    }

    // HXSPRITE.PAS:699
    public bool Activated() => (_status & ActivatedFlag) != 0;
}

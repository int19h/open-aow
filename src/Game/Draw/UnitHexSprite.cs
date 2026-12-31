// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Units;

using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;

using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Draw;

// Status. _showPriority. UnitGraphicsResource. Direction. MoveStep. FlagId. Shadow
public partial class UnitHexSprite(CustomNode? owner) : HexSprite(owner), IClearableSprite
{

    public new const int ClassId = 131_604;

    // A new sprite, a loaded facing of 0, and a dialog portrait face this way. UnitHS.PAS lines 165 and 212.
    internal const int DefaultDirection = 3;

    // UnitHS.PAS line 961. A paused move draws the standing picture. This is not the activated flag of a single-hex sprite.
    internal const int PauseMoveFlag = 0b1000;

    // UnitHS.PAS line 944 clears the pause and leaves the rest of the status byte.
    internal const int PauseMoveClear = 0b1111_0111;

    // UnitHS.PAS line 914. An instant move does not slide between hexes.
    internal const int InstantMoveFlag = 0b0001_0000;

    // UnitHS.PAS line 913 clears the pause and the instant move together.
    internal const int MoveFlagsClear = 0b1110_0111;

    public int Status { get; private set; }

    // visible, edit, selected, paused, instant move
    private int _showPriority = MapObject.StructureSpriteLevel << MapObject.ShowPriorityLevelShift;

    // The images and the sounds of the unit. An army without units has none yet, and a sprite that is
    // disposed has none any more. A reader that runs for one of these asks UnitGraphicsResourceOrNull.
    [AllowNull]
    public UnitGraphicsResource UnitGraphicsResource { get; set; }

    public UnitGraphicsResource? UnitGraphicsResourceOrNull => UnitGraphicsResource;

    public int Direction { get; set; } = DefaultDirection;

    /// <summary>The frame of a move in progress. Null when the sprite is not moving.</summary>
    public int? MoveStep { get; set; }
    // -1 when idle
    public byte FlagId { get; protected set; }

    private UnitShadowHexSprite? _shadow;

    // UnitHS.PAS:168
    public override void Dispose()
    {
        TeardownSequence teardown = new();
        teardown.Step("shadow", step: DestroyShadow);
        teardown.Step("graphics resource", step: () => SetUnitGraphicsResourceIndex(-1));
        teardown.Step("unit sprite", step: base.Dispose);
        teardown.Finish();
    }

    // UnitHS.PAS:219
    public override void SetOwner(CustomNode? owner)
    {
        if (owner != Owner)
        {
            _ = (OwnerOrNull?.RemoveChild(this));

            SetOwnerWithoutNotify(owner);
            _ = (OwnerOrNull?.AddChild(this));
        }
    }

    // UnitHS.PAS:208
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Direction = persister.Byte("Direction", value: Direction.TruncateToByte());
        if (Direction == 0)
        {
            Direction = DefaultDirection;
        }
    }

    // UnitHS.PAS:655
    public override int Level => MapObject.StructureSpriteLevel;

    // UnitHS.PAS:574
    public override bool Visible
    {
        get => (Status & SpriteVisibleFlag) != 0;
        // UnitHS.PAS:569
        set => Status = value ? Status | SpriteVisibleFlag : Status & SpriteVisibleClear;
    }

    // UnitHS.PAS:567
    public override bool IsSelected => (Status & SpriteSelectedFlag) != 0;

    // UnitHS.PAS:228
    public override sbyte HexX => (sbyte)Owner.HexX;

    // UnitHS.PAS:230
    public override sbyte HexY => (sbyte)Owner.HexY;

    // UnitHS.PAS:232
    public override sbyte HexLevel
    {
        get
        {
            Assert(OwnerOrNull is not null, message: "Onwer isn't defined", file: "UnitHS.PAS", line: 557);
            return (sbyte)Owner.HexLevel;
        }
    }

    // UnitHS.PAS:576
    public override bool EditMode
    {
        get => (Status & SpriteEditModeFlag) != 0;
        // UnitHS.PAS:578
        set => Status = value ? Status | SpriteEditModeFlag : Status & SpriteEditModeClear;
    }

    // UnitHS.PAS:651
    public override int GetShowPriority() => _showPriority;

    // UnitHS.PAS:692
    public override void Connect()
    {
        CalculateShowPriority();
        MapField field = Owner;
        _ = field.RemoveChild(this);
        MapLevel level = field.Owner;
        HexNumberWalkData walk = new(field.HexX, field.HexY, radius: 0);
        while (walk.Radius <= 1)
        {
            if (walk.X >= 0 && walk.X < level.Width && walk.Y >= 0 && walk.Y < level.Height)
            {
                _ = level.GetField(walk.X, walk.Y).AddHexSprite(this, walk.HexNumber);
                level.GetField(walk.X, walk.Y).UpdateMapField();
            }

            walk.Advance();
        }
    }

    // UnitHS.PAS:716
    public override void Disconnect()
    {
        if (OwnerOrNull is not null)
        {
            MapField field = Owner;
            MapLevel level = field.Owner;
            HexNumberWalkData walk = new(field.HexX, field.HexY, radius: 0);
            while (walk.Radius <= 1)
            {
                if (walk.X >= 0 && walk.X < level.Width && walk.Y >= 0 && walk.Y < level.Height)
                {
                    _ = level.GetField(walk.X, walk.Y).RemoveHexSprite(this);
                    level.GetField(walk.X, walk.Y).UpdateMapField();
                }

                walk.Advance();
            }

            SetOwner(null);
        }
    }

    // UnitHS.PAS:214
    public override void TerrainChanged(in HexSpriteTerrainInfo info)
    {
        base.TerrainChanged(info);
        CalculateShowPriority();
    }

    // UnitHS.PAS:742
    public override bool PlaceOnMap()
    {
        Connect();
        Owner.Owner.Map.ScannerIconsChangedRadius(Owner.HexX, Owner.HexY, Owner.HexLevel, radius: 0);
        return true;
    }

    // UnitHS.PAS:751
    public override void RemoveFromMap()
    {
        if (OwnerOrNull is not null)
        {
            MapField field = Owner;
            if (Moving())
            {
                CancelMove();
            }

            Disconnect();
            field.UpdateMapField();
            field.Owner.Map.ScannerIconsChangedRadius(field.HexX, field.HexY, field.HexLevel, radius: 0);
        }
    }

    // UnitHS.PAS:809
    public override bool Place(MapContainer map, int pixelX, int pixelY, int hexLevel)
    {
        (int x, int y) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
        return PlaceHex(map, x.TruncateToSByte(), y.TruncateToSByte(), hexLevel.TruncateToSByte());
    }

    // UnitHS.PAS:779
    public override void Remove()
    {
        MapField field = Owner;
        RemoveFromMap();
        if (Visible)
        {
            _ = field.Owner.Map.DynamicVisibleHexSprite.RemoveChild(this);
            Visible = false;
        }
    }

    public virtual void ClearTerrain(MapFieldVisit visit)
    {
        if (visit.HexNumber == 0 && Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            Dispose();
        }
    }

    // UnitHS.PAS:678
    public override int CanMoveOver(in HexSpriteSenderInfo info) => info.HexNumber == 0 ? 0 : 1;

    // UnitHS.PAS:663
    public override void Activate()
    {
        base.Activate();
        CreateShadow();
        UpdateFlagId();
    }

    // UnitHS.PAS:671
    public override void Deactivate()
    {
        DestroyShadow();
        base.Deactivate();
    }

    // UnitHS.PAS:685
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (info.HexNumber <= 7)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveOverFlag;
        }
    }

    // UnitHS.PAS:195
    public override void MakeVisible(VisibilityList visibilityList)
    {
        if ((Status & SpriteVisibleFlag) == 0)
        {
            Status |= SpriteVisibleFlag;
            _ = visibilityList.AddSortChild(this, sortValue: _showPriority);
            // { Read Shadow directly. }
            if (_shadow is not null)
            {
                _ = visibilityList.AddSortChild(sortValue: _shadow.GetShowPriority(), child: _shadow);
            }
        }
    }

    // UnitHS.PAS:613
    public override bool CanSelect(int pixelX, int pixelY)
    {
        if (!Moving())
        {
            (int x, int y) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
            return Owner.HexX == x && Owner.HexY == y;
        }
        else
        {
            return false;
        }
    }

    // UnitHS.PAS:560
    public override void Select() => Status |= SpriteSelectedFlag;

    // UnitHS.PAS:562
    public override void Unselect()
    {
        Status &= SpriteSelectedClear;
        base.Unselect();
    }

    // UnitHS.PAS:627
    public virtual void CalculateShowPriority()
    {
        int x;
        int y;
        MapField field = Owner;
        if (Moving() && Direction is >= 3 and <= 5)
        {
            (x, y) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber: Direction);
            field = Owner.Owner.GetField(x, y);
            (x, y) = HexGeometry.HexToPixel(x, y);
        }
        else
        {
            (x, y) = HexGeometry.HexToPixel(field.HexX, field.HexY);
        }

        HexSprite? hexSprite = field.FindMaxLevelNoneTransparentHexSprite();
        _showPriority = MapObject.PackShowPriority(MapObject.StructureSpriteLevel, row: y + 34 + 6, column: x) + MapObject.ShowPriorityColumnInset;
        if (hexSprite != this && hexSprite is not null && hexSprite.GetShowPriority() >= _showPriority)
        {
            _showPriority = hexSprite.GetShowPriority() + 2;
        }

        (x, y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        SortMapField(Owner.Owner.Map.MapContainer, x - 18, y - HexGeometry.RowPixels, Owner.HexLevel, 64, 64);
    }

    // UnitHS.PAS:766
    public virtual bool MoveTo(MapField field, int moveCost)
    {
        if (OwnerOrNull is not null)
        {
            RemoveFromMap();
        }

        SetOwnerWithoutNotify(field);
        CalculateShowPriority();
        _ = PlaceOnMap();
        _ = field.RemoveChild(this);
        SetOwnerWithoutNotify(null);
        SetOwner(field);
        return true;
    }

    // UnitHS.PAS:793
    public virtual bool PlaceHex(MapContainer map, int hexX, int hexY, int hexLevel)
    {
        MapField field = map.GetField(hexX, hexY, hexLevel);
        SetOwnerWithoutNotify(field);
        CalculateShowPriority();
        bool isPlaced = PlaceOnMap();
        _ = field.RemoveChild(this);
        SetOwnerWithoutNotify(null);
        SetOwner(field);
        return isPlaced;
    }

    // UnitHS.PAS:659
    public virtual void UpdateFlagId() => FlagId = PlayerStructure.IndependentFlag;

    // UnitHS.PAS:910
    public virtual int MoveFirst(int direction, bool instant)
    {
        if (MoveStep is not null)
        {
            CancelMove();
        }

        Status &= MoveFlagsClear;
        if (instant)
        {
            Status |= InstantMoveFlag;
        }

        Direction = direction.TruncateToByte();
        MoveStep = 0;
        CalculateShowPriority();
        return 0;
    }

    // UnitHS.PAS:974
    public virtual int GetMoveSteps()
    {
        return UnitGraphicsResource.MoveAnimationSpeed switch
        {
            0 => 12,
            1 => 10,
            2 => 8,
            3 => 6,
            _ => 8,
        };
    }

    // UnitHS.PAS:176
    public void CreateShadow()
    {
        if (_shadow is not null)
        {
            DestroyShadow();
        }

        if (Engine.StrategicMap.ShowUnitShadows)
        {
            _shadow = new UnitShadowHexSprite(null)
            {
                Holder = CreationHolder(),
                UnitHexSprite = this
            };
        }
    }

    // UnitHS.PAS:185
    public void DestroyShadow()
    {
        if (_shadow is not null)
        {
            try
            {
                if (Visible)
                {
                    _ = Owner.Owner.Map.DynamicVisibleHexSprite.RemoveChild(_shadow);
                }

                _shadow.Dispose();
            }
            finally
            {
                _shadow = null;
            }
        }
    }

    // UnitHS.PAS:584
    public int UnitGraphicsResourceIndex => UnitGraphicsResourceOrNull is not null ? UnitGraphicsResource.Index : -1;

    // UnitHS.PAS:594
    public void SetUnitGraphicsResourceIndex(int index)
    {
        if (UnitGraphicsResourceOrNull?.Index != index)
        {
            // Dispose passes -1 for a sprite that never reached an engine. It has no resource.
            UnitGraphicsResource = FindEngine()?.GamePack.UnitGraphicsResources.GetUnitGraphicsResourceOrNull(index);
        }
    }

    // UnitHS.PAS:902
    public void SetDirection(int direction)
    {
        if (direction != Direction)
        {
            if (Moving())
            {
                CancelMove();
            }

            Direction = direction;
        }
    }

    // UnitHS.PAS:920
    public int? GetMoveStatus()
    {
        if (MoveStep is { } step)
        {
            int moveSteps = GetMoveSteps();
            if (step < moveSteps)
            {
                int moveSteps2 = GetMoveSteps();
                return Round((double)(step * 100) / moveSteps2).TruncateToSByte();
            }
            else
            {
                return 100;
            }
        }
        else
        {
            return null;
        }
    }

    // UnitHS.PAS:929. A status below 0 clears the step. Callers still pass that clear as -1.
    // The step is stored before the limit is read, because an army's GetMoveSteps uses MoveSteps only while the sprite is moving.
    public void SetMoveStatus(int moveStatus)
    {
        if (moveStatus >= 0)
        {
            int step = (((GetMoveSteps() * moveStatus) + 50) / 100).TruncateToSByte();
            MoveStep = step;
            int moveSteps = GetMoveSteps();
            if (step > moveSteps)
            {
                MoveStep = GetMoveSteps().TruncateToSByte();
            }
        }
        else
        {
            MoveStep = null;
        }
    }

    // UnitHS.PAS:940. A sprite that is not moving has no next status.
    public sbyte? MoveNext()
    {
        if (MoveStep is { } step)
        {
            Status &= PauseMoveClear;
            int moveSteps = GetMoveSteps();
            if (step < moveSteps)
            {
                int next = (step + 1).TruncateToSByte();
                MoveStep = next;
                int moveSteps2 = GetMoveSteps();
                return (sbyte)Round((double)(next * 100) / moveSteps2);
            }
            else
            {
                return 100;
            }
        }
        else
        {
            return null;
        }
    }

    // UnitHS.PAS:956
    public bool Moving() => MoveStep is not null;

    // UnitHS.PAS:960
    public void PauseMove() => Status |= PauseMoveFlag;

    // UnitHS.PAS:964
    public void CancelMove()
    {
        if (MoveStep is not null)
        {
            MoveStep = null;
            Status &= MoveFlagsClear;
        }
    }
}

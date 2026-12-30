// Translated from HSEngine.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiStrings;
namespace Aow.Game.World;

// a hexagon sprite drawn from a resource. FResource (the resource. until the object is linked
// it holds the resource id, persisted as id 1), FStatus
public partial class MapObject(CustomNode? owner) : HexSprite(owner), IClearableSprite
{
    public new const int ClassId = 65_878;

    /// <summary>
    /// A hex sprite below this level does not block placement. A road is a separate exception where a method says so.
    /// MAPOBJ.PAS line 674, Crops.pas line 235.
    /// </summary>
    internal const int PlaceableSpriteLevel = 10;

    /// <summary>
    /// Hex sprites at this level and above block a crop. Map objects and structures draw here.
    /// MAPOBJ.PAS sets the resource level to 26, and Crops.pas line 450 rejects a sprite at that level.
    /// </summary>
    internal const int StructureSpriteLevel = 26;

    /// <summary>
    /// Flag events, the center view marker, a watcher and the animations that must draw in front of a structure use this level.
    /// FlagEvents.pas line 173, CenterViewLoc.pas line 88, GlobalTargetSpells.pas line 999, and the same level on the structure animations.
    /// </summary>
    internal const int ForegroundSpriteLevel = 27;

    /// <summary>
    /// Storms, twinkles, frozen water and the mastery cast animations draw one level in front of the foreground sprites.
    /// Storms.pas line 222, Animation.pas line 539, Structur.PAS line 4279, GlobalSpells.pas line 1346, GlobalEnchantmentSpells.pas lines 726 and 1616.
    /// </summary>
    internal const int AboveForegroundSpriteLevel = 28;

    /// <summary>
    /// Bird's eye view and conceal area draw at this level, above the mastery animations.
    /// GlobalSpells.pas lines 227 and 434 return $78000000, which is this level in the show-priority key.
    /// </summary>
    internal const int SpellAreaSpriteLevel = 30;

    /// <summary>
    /// A city overlay and a sanctuary overlay draw this many sprite levels above their structure.
    /// City.pas line 697 and MagicSanctuary.pas line 75 add $8000000.
    /// </summary>
    internal const int OverlayLevelRaise = 2;

    /// <summary>
    /// A combat terrain shadow draws this many sprite levels below the terrain pixel field.
    /// CombatTerrain.pas line 74 subtracts $8000000. The overlay raise is a separate fact.
    /// </summary>
    internal const int TerrainShadowLevelDrop = 2;

    /// <summary>
    /// Bit where the sprite level starts in a show-priority key. The row and the column sit below it.
    /// </summary>
    internal const int ShowPriorityLevelShift = 26;

    /// <summary>
    /// Bit where the pixel row starts in a show-priority key. The column sits below it.
    /// </summary>
    internal const int ShowPriorityRowShift = 13;

    /// <summary>
    /// The row and the column of a show-priority key. The level occupies the bits above this mask.
    /// </summary>
    internal const int ShowPriorityPixelMask = (1 << ShowPriorityLevelShift) - 1;

    /// <summary>
    /// Columns added to the hex pixel in the sort key of a single hex, an item and a unit.
    /// The isometric hex adds the pixel origin instead. HXSPRITE.PAS line 718, Army.PAS line 5245, UnitHS.PAS line 643.
    /// </summary>
    internal const int ShowPriorityColumnInset = 16;

    // The creator of the object sets its resource next, and a load links it or fails. A reader that runs
    // before that asks ResourceOrNull.
    private MapObjectResource _resource = null!;

    public override string ToString() => Describe(() =>
    {
        int resourceId = ResourceLinked && ResourceOrNull is not null ? _resource.ResourceId : _unlinkedResourceId;
        string location = OwnerOrNull is null ? "no-owner" : string.Create(CultureInfo.InvariantCulture, handler: $"({Owner.HexX},{Owner.HexY} L{Owner.HexLevel})");
        return string.Create(CultureInfo.InvariantCulture, handler: $"{GetType().Name} res={resourceId} status={Status} {location}");
    });

    // MAPOBJ.PAS:88
    public bool ResourceLinked
    {
        get => Status.Contains(MapObjectStatuses.ResourceLinked);
        // MAPOBJ.PAS:93
        set => Status = value
            ? Status | MapObjectStatuses.ResourceLinked
            : Status & ~MapObjectStatuses.ResourceLinked;
    }

    // MAPOBJ.PAS:138
    public override FootprintCell<TerrainType> GetTerrain(int index)
    {
        FootprintCell<TerrainType> result = _resource.TerrainList.GetTerrain(index);
        return Status.Contains(MapObjectStatuses.EditMode) && result.Value is not null ? FootprintCell<TerrainType>.Keep : result;
    }

    // MAPOBJ.PAS:145
    public override void SetTerrain(int index, FootprintCell<TerrainType> terrain) => _resource.TerrainList.SetTerrain(index, terrain: terrain);

    // MAPOBJ.PAS:150
    public override int TerrainCount => _resource.TerrainList.Count;

    // MAPOBJ.PAS:155
    public override FootprintCell<OverlayType> GetOverlay(int index)
    {
        FootprintCell<OverlayType> result = _resource.TerrainList.GetOverlay(index);
        return Status.Contains(MapObjectStatuses.EditMode) && result.Value is not null ? FootprintCell<OverlayType>.Keep : result;
    }

    // MAPOBJ.PAS:162
    public override void SetOverlay(int index, FootprintCell<OverlayType> overlay) => _resource.TerrainList.SetOverlay(index, overlay: overlay);

    // MAPOBJ.PAS:167
    public override int OverlayCount => _resource.TerrainList.Count;

    // MAPOBJ.PAS:16
    public override int Level => _resource.Level;

    // MAPOBJ.PAS:29
    public override bool Visible
    {
        get => Status.Contains(MapObjectStatuses.Visible);
        // MAPOBJ.PAS:8
        set
        {
            if (value)
            {
                Status |= MapObjectStatuses.Visible;
            }
            else
            {
                if (Status.Contains(MapObjectStatuses.Visible))
                {
                    Status &= ~MapObjectStatuses.Visible;
                }
            }
        }
    }

    // MAPOBJ.PAS:133
    public override bool IsSelected => Status.Contains(MapObjectStatuses.Selected);

    // MAPOBJ.PAS:45
    public override sbyte HexX
    {
        get
        {
            Assert(OwnerOrNull is not null, message: "Owner not set", file: "MAPOBJ.PAS", line: 47);
            return (sbyte)Owner.HexX;
        }
    }

    // MAPOBJ.PAS:51
    public override sbyte HexY
    {
        get
        {
            Assert(OwnerOrNull is not null, message: "Owner not set", file: "MAPOBJ.PAS", line: 53);
            return (sbyte)Owner.HexY;
        }
    }

    // MAPOBJ.PAS:57
    public override sbyte HexLevel
    {
        get
        {
            Assert(OwnerOrNull is not null, message: "Owner not set", file: "MAPOBJ.PAS", line: 59);
            return (sbyte)Owner.HexLevel;
        }
    }

    // MAPOBJ.PAS:40
    public override bool EditMode
    {
        get => Status.Contains(MapObjectStatuses.EditMode);
        // MAPOBJ.PAS:35
        // { Value is not used: the edit mode is only ever switched on }
        set => Status |= MapObjectStatuses.EditMode;
    }

    // Level sits above the pixel row, and the row sits above the pixel column.
    internal static int PackShowPriority(int level, int row, int column)
        => (level << ShowPriorityLevelShift) + (row << ShowPriorityRowShift) + column;

    // PoisonC.pas:68. A cloud draws this many sprite levels above the priority it inherits.
    internal const int CloudLevelRaise = 3;

    // MAPOBJ.PAS:214
    public override int GetShowPriority()
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        return _resource.ShowPriorityOffset + (pixelY << ShowPriorityRowShift) + pixelX;
    }

    // MAPOBJ.PAS:235
    public override void Connect() => Status |= MapObjectStatuses.PlacedOnMap;

    // MAPOBJ.PAS:240
    public override void Disconnect()
    {
        Owner = null;
        Status &= ~MapObjectStatuses.PlacedOnMap;
    }

    // MAPOBJ.PAS:222
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        if (_resource.ImageSequenceList is null)
        {
            ImageDraw.Required(_resource.ImageLibrary, index: 0).Show(pixelX - pixelXSurface - HexGeometry.PixelOrigin, pixelY - pixelYSurface, lockedSurface);
        }
        else
        {
            _resource.ShowComplexImage(pixelX - pixelXSurface - HexGeometry.PixelOrigin, pixelY - pixelYSurface, lockedSurface, index: 0, offset: (uint)(Owner.HexX + (Owner.HexY * 16)));
        }
    }

    // MAPOBJ.PAS:252
    public override bool PlaceOnMap()
    {
        Connect();
        if (_resource.TerrainList.GetTerrain(0).Value is not null || _resource.TerrainList.GetOverlay(0).Value is not null)
        {
            Owner.UpdateTerrain();
        }

        if (Level <= MapField.StaticSpriteLevel)
        {
            MapField? mapField = Owner;
            mapField.Owner.Map.InvalidateStaticScene(mapField.HexX, mapField.HexY, mapField.HexLevel);
        }

        if (!EditMode)
        {
            MapField? mapField = Owner;
            mapField.Owner.Map.TerrainChangedRadius(mapField.HexX, mapField.HexY, mapLevel: mapField.HexLevel, radius: 0);
        }

        return true;
    }

    // MAPOBJ.PAS:266
    public override void RemoveFromMap()
    {
        if (Status.Contains(MapObjectStatuses.PlacedOnMap))
        {
            if (OwnerOrNull is not null)
            {
                MapField mapField = Owner;
                Disconnect();
                if (!mapField.Owner.Map.Status.Contains(HexSpriteMapStatuses.Destroying))
                {
                    if (GetTerrain(0).Value is not null || GetOverlay(0).Value is not null)
                    {
                        mapField.UpdateTerrain();
                    }

                    if (Level <= MapField.StaticSpriteLevel && Visible)
                    {
                        mapField.Owner.Map.StaticSceneInvalid = true;
                    }
                }

                if (!EditMode)
                {
                    mapField.Owner.Map.TerrainChangedRadius(mapField.HexX, mapField.HexY, mapLevel: mapField.HexLevel, radius: 0);
                }
            }

            Status &= ~MapObjectStatuses.PlacedOnMap;
        }
    }

    // MAPOBJ.PAS:341
    public override bool MainPlace(MapContainer mapContainer, int pixelX, int pixelY, int hexLevel)
    {
        bool result;
        if (!Status.Contains(MapObjectStatuses.PlacedOnMap))
        {
            (int hexX, int hexY) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
            if (EditMode || CanPlace(mapContainer, hexX.TruncateToSByte(), hexY.TruncateToSByte(), hexLevel.TruncateToSByte()))
            {
                result = PlaceHex(mapContainer, hexX.TruncateToSByte(), hexY.TruncateToSByte(), hexLevel.TruncateToSByte());
                if (result)
                {
                    Activate();
                }
                else
                {
                    MainRemove();
                }
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // MAPOBJ.PAS:363
    public override void MainRemove()
    {
        if (Status.Contains(MapObjectStatuses.Selected))
        {
            Unselect();
        }

        if (Status.Contains(MapObjectStatuses.Activated))
        {
            Deactivate();
        }

        if (Status.Contains(MapObjectStatuses.PlacedOnMap))
        {
            Remove();
        }
    }

    // MAPOBJ.PAS:206
    public override bool Place(MapContainer mapContainer, int pixelX, int pixelY, int hexLevel)
    {
        (int hexX, int hexY) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
        return PlaceHex(mapContainer, hexX.TruncateToSByte(), hexY.TruncateToSByte(), hexLevel.TruncateToSByte());
    }

    // MAPOBJ.PAS:291
    public override void Remove()
    {
        MapField? mapField = Owner;
        RemoveFromMap();
        if (Visible)
        {
            _ = (Level <= MapField.StaticSpriteLevel ? mapField.Owner.MapContainer.Map.StaticVisibleHexSprite : mapField.Owner.MapContainer.Map.DynamicVisibleHexSprite).RemoveChild(this);

            Visible = false;
        }
    }

    // MAPOBJ.PAS:246
    public override bool Loaded()
    {
        Connect();
        return true;
    }

    public virtual void ClearTerrain(MapFieldVisit visit)
    {
        if (GetTerrain(visit.HexNumber).Value is not null || visit.HexNumber == 0)
        {
            Dispose();
        }
    }

    // MAPOBJ.PAS:330
    public override void Activate() => Status |= MapObjectStatuses.Activated;

    // MAPOBJ.PAS:335
    public override void Deactivate()
    {
        base.Deactivate();
        Status &= ~MapObjectStatuses.Activated;
    }

    // MAPOBJ.PAS:117
    public override void MakeVisible(VisibilityList visibilityList)
    {
        if (!Status.Contains(MapObjectStatuses.Visible))
        {
            Status |= MapObjectStatuses.Visible;
            _ = visibilityList.AddSortChild(this, sortValue: GetShowPriority());
        }
    }

    // MAPOBJ.PAS:126
    // A sprite is picked on the map that the engine runs.
    public override bool CanSelect(int pixelX, int pixelY) => _resource.Engine.HexSpriteMap!.Status.Contains(HexSpriteMapStatuses.Editting) && _resource.TerrainList.Count != 0 && (_resource.TerrainList.GetTerrain(0).Value is not null || _resource.TerrainList.GetOverlay(0).Value is not null);

    // MAPOBJ.PAS:172
    public override void Select() => Status |= MapObjectStatuses.Selected;

    // MAPOBJ.PAS:177
    public override void Unselect()
    {
        base.Unselect();
        Status &= ~MapObjectStatuses.Selected;
    }

    // MAPOBJ.PAS:21
    public override string EditName() => IsEmpty(_resource.Name) ? _resource.ResourceEditName() : _resource.Name;

    // MAPOBJ.PAS:63
    public virtual MapObjectResourceList GetResourceList(GameEngine engine) => engine.GamePack.MapObjectResourceList;

    // MAPOBJ.PAS:68
    public virtual void SetResource(MapObjectResource resource) => _resource = resource;

    // MAPOBJ.PAS:307
    public virtual bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        if (hexX >= 0 && hexY >= 0 && hexLevel >= 0 && hexX < mapContainer.Width && hexY < mapContainer.Height && hexLevel < mapContainer.LevelCount)
        {
            MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
            HexSprite? hexSprite = mapField.FindMaxLevelNoneTransparentHexSprite();
            bool isPlaceable = hexSprite is null || hexSprite.Level < PlaceableSpriteLevel;
            if (isPlaceable)
            {
                isPlaceable = mapField.CanChangeTerrain(overlay: GetOverlay(0), sender: this, terrain: GetTerrain(0));
            }

            return isPlaceable;
        }
        else
        {
            return false;
        }
    }

    // MAPOBJ.PAS:324
    public virtual bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        Owner = mapContainer.GetField(hexX, hexY, hexLevel);
        return PlaceOnMap();
    }

    public virtual MapObjectResource Resource => _resource;
    public MapObjectResource? ResourceOrNull => Resource;

    protected T GetResource<T>() where T : MapObjectResource => (T)_resource;

    internal void SetResourceWithoutOverrides(MapObjectResource resource) => _resource = resource;

    public MapObjectStatuses Status { get; protected set; }
}

// Translated from HxBridge.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl.Host;
namespace Aow.Game.World.Hexes;

// _terrain, Direction (null when no direction is valid), SideA, SideB
public class HexBridge(CustomNode? owner) : AbstractRoad(owner), IFieldLink
{

    // HxBridge.pas:84
    public new const int ClassId = 133_242;

    private int _terrain;

    public int? Direction { get; private set; }

    private readonly List<byte> _sideA = [];
    private readonly List<byte> _sideB = [];

    // HxBridge.pas:100
    public override FootprintCell<TerrainType> GetTerrain(int index) => index == 0 ? FootprintCell<TerrainType>.FromOriginal(_terrain) : FootprintCell<TerrainType>.Outside;

    // HxBridge.pas:89. A bridge draws in the structure band, above a road.
    public override int Level => StructureSpriteLevel;

    // HxBridge.pas:105. The extra 8 is the sort point of this picture. The hex pixel already holds the origin.
    public override int GetShowPriority()
    {
        MapField mapField = Owner;
        int pixelX = (mapField.HexX * HexGeometry.ColumnPixels) + HexGeometry.PixelOrigin;
        int pixelY = ((mapField.HexX & 1) * (HexGeometry.RowPixels / 2)) + (mapField.HexY * HexGeometry.RowPixels);

        return PackShowPriority(StructureSpriteLevel, row: pixelY, column: pixelX) + 8;
    }

    // HxBridge.pas:117
    public override void Connect()
    {
        MapLevel level = Owner.Owner;
        HexNumberWalkData walk = new(Owner.HexX, Owner.HexY, radius: 1);
        while (walk.Radius <= 1)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                _ = level.GetField(walk.X, walk.Y).AddHexSprite(this, walk.HexNumber);
            }

            // The original advances inside the test, so a neighbour off the map holds it for ever (deviations.md section 119).
            walk.Advance();
        }

        base.Connect();
    }

    // HxBridge.pas:135
    public override void Disconnect()
    {
        MapLevel level = Owner.Owner;
        HexNumberWalkData walk = new(Owner.HexX, Owner.HexY, radius: 1);
        while (walk.Radius <= 1)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                _ = level.GetField(walk.X, walk.Y).RemoveHexSprite(this);
            }

            // Section 119, as in Connect.
            walk.Advance();
        }

        base.Disconnect();
    }

    // The resource gives the terrain. A terrain change replaces the resource, and the original keeps the old
    // terrain until the next load (HxBridge.pas:327), so a bridge that freezes answers water and the ice
    // under it gets no timer (deviations.md section 146).
    public override void SetResource(MapObjectResource value)
    {
        base.SetResource(value);
        if (!GateSwitches.EmulateOriginalBugs)
        {
            _terrain = value.TerrainList.Terrain[0].ToOriginal();
        }
    }

    // HxBridge.pas:321
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo message)
    {
        UpdateTransitions();
        if (Direction is null)
        {
            Dispose();
        }
    }

    // HxBridge.pas:186
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        // A bridge without a direction has no picture, so its number -1 fails there, as in the original.
        ImageDraw.Required(base.Resource.ImageLibrary, index: Direction ?? -1).Show(pixelX - pixelXSurface - 23, pixelY - pixelYSurface - 20, lockedSurface);
    }

    // The ways of MoveExclusive, from each side to the other one.
    IReadOnlyList<FieldLink> IFieldLink.Links
    {
        get
        {
            return [.. Join(_sideA, targets: _sideB), .. Join(_sideB, targets: _sideA)];

            IEnumerable<FieldLink> Join(List<byte> sources, List<byte> targets)
                => from source in sources from target in targets select new FieldLink(Place(source), Target: Place(target), IsFree: false);

            MapCoordinate Place(byte hexNumber)
            {
                (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber: hexNumber);
                return new MapCoordinate(hexX, Y: hexY, MapLevel: Owner.HexLevel);
            }
        }
    }

    // HxBridge.pas:160
    public override void MoveExclusive(in HexSpriteSenderInfo info)
    {
        if (info.HexNumber != 0)
        {
            MapField mapField;
            if (_sideA.IndexOf((byte)info.HexNumber) != -1)
            {
                for (int i = 0, last = _sideB.Count - 1; i <= last; i++)
                {
                    int sideB = _sideB[i];
                    (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber: sideB);
                    mapField = Engine.StrategicMap.MapContainer.GetField(hexX, hexY, Owner.HexLevel);
                    // A far field with no terrain is not a destination. ExecuteExternalMove treats a cost of -1 as the source points.
                    if (mapField.TryGetTerrain() is not null)
                    {
                        ((MoveControl)info.Sender).ExecuteExternalMove(info.MapField, target: mapField, movePoints: ((MoveControl)info.Sender).MovePointTable.CostOf(mapField.TerrainNumber, overlayIndex: mapField.OverlayType.ToOriginal() - MovementTables.FirstOverlay));
                    }
                }
            }
            else
            {
                if (_sideB.IndexOf((byte)info.HexNumber) != -1)
                {
                    for (int i = 0, last = _sideA.Count - 1; i <= last; i++)
                    {
                        int sideA = _sideA[i];
                        (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(Owner.HexX, Owner.HexY, hexNumber: sideA);
                        mapField = Engine.StrategicMap.MapContainer.GetField(hexX, hexY, Owner.HexLevel);
                        if (mapField.TryGetTerrain() is not null)
                        {
                            ((MoveControl)info.Sender).ExecuteExternalMove(info.MapField, target: mapField, movePoints: ((MoveControl)info.Sender).MovePointTable.CostOf(mapField.TerrainNumber, overlayIndex: mapField.OverlayType.ToOriginal() - MovementTables.FirstOverlay));
                        }
                    }
                }
            }
        }
    }

    // HxBridge.pas:194
    public override void Activate()
    {
        base.Activate();
        UpdateExclusiveMoves();
    }

    // HxBridge.pas:153
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (info.HexNumber != 0)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveExclusiveFlag;
        }
    }

    // HxBridge.pas:94
    public override bool LinkToResource(GameEngine engine)
    {
        bool result = base.LinkToResource(engine);
        _terrain = base.Resource.TerrainList.Terrain[0].ToOriginal();
        return result;
    }

    // HxBridge.pas:200
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
        return base.CanPlace(mapContainer, hexX, hexY, hexLevel) && (DirectionValid(mapField, direction: 0) || DirectionValid(mapField, direction: 1) || DirectionValid(mapField, direction: 2));
    }

    // HxBridge.pas:209
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
        HexSprite? road = mapField.FindHexSprite(typeof(AbstractRoad));
        road?.Dispose();

        CustomNode? previous = OwnerOrNull;
        Owner = mapField;
        Status |= MapObjectStatuses.PlacedOnMap;
        // A field without a terrain yet gives -1, as the original reads it (HxBridge.pas:209).
        _terrain = mapField.TerrainNumber;
        // { Original bug: refresh the old owner's owner as a map field. }
        // FOwner lives on TEObject, so the old owner has it. A nil owner or a non-field owner is undefined in the original, so skip it.
        if (previous?.Owner is MapField previousField)
        {
            previousField.UpdateOverlayType();
        }

        mapField.UpdateOverlayType();
        mapContainer.Map.InvalidateStaticScene(hexX, hexY, hexLevel);
        UpdateTransitions();
        return Direction is not null;
    }

    // HxBridge.pas:309
    public override void UpdateTransitions()
    {
        if (Direction is not { } current || !DirectionValid(Owner, direction: current))
        {
            if (DirectionValid(Owner, direction: 1))
            {
                Direction = 1;
            }
            else
            {
                if (DirectionValid(Owner, direction: 2))
                {
                    Direction = 2;
                }
                else
                {
                    if (DirectionValid(Owner, direction: 0))
                    {
                        Direction = 0;
                    }
                    else
                    {
                        if (Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
                        {
                            Direction = null;
                        }
                    }
                }
            }

            UpdateExclusiveMoves();
        }
    }

    // HxBridge.pas:229
    public bool DirectionValid(MapField mapField, int direction)
    {
        MapLevel level = mapField.Owner;
        (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(mapField.HexX, mapField.HexY, hexNumber: direction + 1);
        if (hexX >= 0 && hexY >= 0 && hexX < level.Width && hexY < level.Height)
        {
            if (Land(level.GetField(hexX, hexY)))
            {
                (hexX, hexY) = HexGeometry.CenterHexNumberToHex(mapField.HexX, mapField.HexY, hexNumber: direction + 1 + (HexGeometry.NeighborCount / 2));
                if (hexX >= 0 && hexY >= 0 && hexX < level.Width && hexY < level.Height)
                {
                    return Land(level.GetField(hexX, hexY));
                }
            }
        }

        return false;
    }

    // HxBridge.pas:246
    public void UpdateExclusiveMoves()
    {
        _sideB.Clear();
        _sideA.Clear();
        if (Direction is not null)
        {
            MapLevel level = Owner.Owner;
            int hexX = Owner.HexX;
            int hexY = Owner.HexY;
            switch (Direction)
            {
                case 0:
                    (int x, int y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 2);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(2);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 3);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(3);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 5);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(5);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 6);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(6);
                    }

                    break;
                case 1:
                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 3);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(3);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 4);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(4);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 6);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(6);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 1);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(1);
                    }

                    break;
                case 2:
                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 1);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(1);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 2);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideB.Add(2);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 4);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(4);
                    }

                    (x, y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: 5);
                    if (IsExclusiveSide(level, x, y))
                    {
                        _sideA.Add(5);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    // The original reads a neighbour off the map here (HxBridge.pas:246, deviations.md section 119).
    private static bool IsExclusiveSide(MapLevel level, int x, int y)
        => x >= 0 && y >= 0 && x < level.Width && y < level.Height && !Land(level.GetField(x, y));

    private static bool Land(int terrain)
        => (byte)terrain is not ((byte)TerrainType.Water or (byte)TerrainType.Ice or (byte)TerrainType.Lava or (byte)TerrainType.UndergroundWater or (byte)TerrainType.UndergroundIce);

    // The land test of a field. A field without a terrain yet reads -1, which counts as land, as in the
    // original (HxBridge.pas:229): a bridge beside such a field in play stays valid.
    private static bool Land(MapField field) => Land(field.TerrainNumber);

    public new class Resource : AbstractRoadResource
    {
        public Resource(CustomNode? owner) : base(owner) => Level = PlaceableSpriteLevel;

        // HxBridge.pas:348
        public new const int ClassId = 133_243;

        // HxBridge.pas:338
        public override int ResourceUserClassId() => HexBridge.ClassId;

        // HxBridge.pas:343
        public override string ResourceEditName() => HexText.BridgeText;

    }
}

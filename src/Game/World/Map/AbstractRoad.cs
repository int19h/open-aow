// Translated from HSEngine.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;

namespace Aow.Game.World.Map;

// the base of roads and bridges
public class AbstractRoad(CustomNode? owner) : MapObject(owner)
{
    public new const int ClassId = 65_906;

    // MAPOBJ.PAS:723. A road sits at the first level that blocks placement.
    public override int Level => PlaceableSpriteLevel;

    // MAPOBJ.PAS:727. $28000000 is this level packed above the two pixel fields.
    public override int GetShowPriority()
    {
        int pixelX = (Owner.HexX * HexGeometry.ColumnPixels) + HexGeometry.PixelOrigin;
        int pixelY = ((Owner.HexX & 1) * (HexGeometry.RowPixels / 2)) + (Owner.HexY * HexGeometry.RowPixels);
        return PackShowPriority(PlaceableSpriteLevel, row: pixelY, column: pixelX);
    }

    // MAPOBJ.PAS:848. At MAPOBJ.PAS:852 of the original Keep and an empty notice are
    // both -1, so the body stays idle there. A notice with no terrain is not a replacement
    // candidate (issue 548, docs/specs/deviations.md section 56), so a value cell stays and the road is not removed.
    public override void ChangeTerrain(in HexSpriteTerrainInfo message)
    {
        if (message.HexNumber == 0 && message.TryGetTerrain() is { } terrain && GetTerrain(0).Value != terrain)
        {
            int classId = Resource.EngineClass.ClassId;
            // Every road resource has the control of the roads.
            MapObjectResource? replacement = Resource.TerrainControl!.GetRandomResource(terrainType: message.TryGetTerrain(), classId);
            if (replacement is not null)
            {
                SetResource(replacement);
                UpdateTransitions();
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                // A road changes on the map that the engine runs.
                Resource.Engine.HexSpriteMap!.MapContainer.Map.InvalidateStaticScene(hexX, hexY, hexLevel);
            }
            else
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                if (Resource.TerrainControl.Place(Owner.Owner.Owner, hexX, hexY, mapLevel: hexLevel, terrainType: message.TryGetTerrain()) is null)
                {
                    Dispose();
                }
            }
        }
    }

    // MAPOBJ.PAS:843
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo message) => UpdateTransitions();

    // MAPOBJ.PAS:823
    public override void Activate() => UpdateTransitions();

    // MAPOBJ.PAS:828
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool isMatchingTerrain = hexX >= 0 && hexY >= 0 && hexLevel >= 0 && hexX < mapContainer.Width && hexY < mapContainer.Height && hexLevel < mapContainer.LevelCount;
        if (isMatchingTerrain)
        {
            // MAPOBJ.PAS:834 compares the field's number with the stored one, so a field with no terrain (-1)
            // takes a road whose cell stores -1.
            MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
            isMatchingTerrain = Resource.TerrainList.GetTerrain(0).ToOriginal() == mapField.TerrainNumber;
        }
        if (isMatchingTerrain)
        {
            HexSprite? hexSprite = mapContainer.GetField(hexX, hexY, hexLevel).FindMaxLevelNoneTransparentHexSprite();
            return hexSprite is null || hexSprite.Level < PlaceableSpriteLevel || hexSprite is AbstractRoad;
        }
        else
        {
            return false;
        }
    }

    // MAPOBJ.PAS:819
    public virtual void UpdateTransitions()
    {
    }
}

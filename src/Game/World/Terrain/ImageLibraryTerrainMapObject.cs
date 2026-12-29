// Translated from ILTer.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl.Host;

namespace Aow.Game.World.Terrain;

// { The ILTer unit of HSEPack.dpl: image library terrain, multi-hexagon objects that show one image
//   per terrain type (TILTerrainMO, ClassID $20186; resource TILTerrainMOR, $20187), and the fixed
//   variant that keeps its terrain type and updates the map terrain instead
//   (TFixedILTerrainMO, $20188; TFixedILTerrainMOR, $20189). }
// _imageIndex, _terrainType
public class ImageLibraryTerrainMapObject(CustomNode? owner) : MultiHexMapObject(owner)
{

    // ILTer.pas:79
    public new const int ClassId = 131_462;

    // ILTer.pas:164
    public override FootprintCell<TerrainType> GetTerrain(int index)
    {
        FootprintCell<TerrainType> result = Resource.TerrainList.GetTerrain(index);
        return result.Value is not null ? TerrainType : result;
    }

    // ILTer.pas:131
    public override bool CanChangeTerrain(in HexSpriteSenderInfo info) => Resource.TerrainList.GetTerrain(info.HexNumber).Value is null || GetMostFrequentMapFieldTerrainType(Owner.Owner, StoredHexX, StoredHexY, defaultValue: TerrainType.Value) == info.MapField.TryGetTerrain();

    // ILTer.pas:152
    public override void ChangeTerrain(in HexSpriteTerrainInfo info)
    {
        if (Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            if (ValidTerrainType(info.TryGetTerrain()))
            {
                TerrainType = FootprintCell<TerrainType>.OfOptional(info.TryGetTerrain());
                ImageIndex = GetTerrainTypeImage(info.TryGetTerrain());
            }
            else
            {
                Dispose();
            }
        }
    }

    // ILTer.pas:140
    public override void TerrainChanged(in HexSpriteTerrainInfo info)
    {
        if (Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            if (ValidTerrainType(info.TryGetTerrain()))
            {
                TerrainType = FootprintCell<TerrainType>.OfOptional(info.TryGetTerrain());
                ImageIndex = GetTerrainTypeImage(info.TryGetTerrain());
            }
            else
            {
                Dispose();
            }
        }
    }

    // ILTer.pas:170
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        // An image index below 0 is in front of the library (docs/specs/deviations.md section 56).
        if (ImageIndex < 0)
        {
            return;
        }

        (int pixelX, int pixelY) = HexGeometry.HexToPixel(StoredHexX, StoredHexY);
        if (Resource.ImageSequenceList is null)
        {
            // The offsets live on the multi-hex resource. Another resource throws, as the old cast did.
            MultiHexMapObjectResource placed = GetResource<MultiHexMapObjectResource>();
            ImageDraw.Required(Resource.ImageLibrary, index: ImageIndex).Show(pixelX - pixelXSurface + placed.ImageOffsetX, pixelY - pixelYSurface + placed.ImageOffsetY, lockedSurface);
        }
        else
        {
            Resource.ShowComplexImage(pixelX - pixelXSurface, pixelY - pixelYSurface, lockedSurface, index: ImageIndex, offset: (uint)(pixelX + pixelY));
        }
    }

    // ILTer.pas:184
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        if (result)
        {
            TerrainType = GetValidTerrainType(Owner.Owner, StoredHexX, StoredHexY);
        }

        return result;
    }

    // ILTer.pas:191
    public override bool Loaded() => base.PlaceOnMap();

    // ILTer.pas:255
    public override void Activate()
    {
        base.Activate();
        TerrainType = GetValidTerrainType(Owner.Owner, StoredHexX, StoredHexY);
        ApplyStoredTerrainImage();
    }

    // ILTer.pas:196
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool canPlaceHere = true;
        int count = Resource.TerrainList.Count;
        TerrainType = GetValidTerrainType(mapContainer[hexLevel], hexX, hexY);
        HexNumberWalkData walk = new(hexX, hexY, radius: 0);
        while (canPlaceHere && walk.HexNumber < count)
        {
            FootprintCell<TerrainType> terrainType = GetTerrain(walk.HexNumber);
            FootprintCell<OverlayType> overlay = GetOverlay(walk.HexNumber);
            if ((terrainType.Value is not null || overlay.Value is not null) && walk.X >= 0 && walk.Y >= 0 && walk.X < mapContainer.Width && walk.Y < mapContainer.Height)
            {
                HexSprite? hexSprite = mapContainer.GetField(walk.X, walk.Y, hexLevel).FindMaxLevelNoneTransparentHexSprite();
                canPlaceHere = hexSprite is null || CanPlaceOnHexSprite(hexSprite);
            }

            walk.Advance();
        }

        if (canPlaceHere)
        {
            TerrainList terrainList = new();
            terrainList.Assign(Resource.TerrainList);
            for (int terrainIndex = 0, last = terrainList.Count - 1; terrainIndex <= last; terrainIndex++)
            {
                if (terrainList.GetTerrain(terrainIndex).Value is not null)
                {
                    terrainList.SetTerrain(terrainIndex, terrain: TerrainType);
                }
            }

            canPlaceHere = canPlaceHere && mapContainer.Map.CanChangeTerrain(this, hexX, hexY, hexLevel, terrainList: terrainList);
        }

        return canPlaceHere;
    }

    // ILTer.pas:236
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool result = base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
        if (result)
        {
            result = false;
            TerrainType = GetValidTerrainType(mapContainer[hexLevel], hexX, hexY);
            if (TerrainType.Value is not null)
            {
                ApplyStoredTerrainImage();
                if (ImageIndex != -1)
                {
                    if (!EditMode)
                    {
                        OverrideTerrain();
                    }

                    return true;
                }
            }
        }

        return result;
    }

    // ILTer.pas:89
    public virtual bool ValidTerrainType(TerrainType? terrainType)
    {
        if (terrainType is not null)
        {
            int index = GetTerrainTypeImage(terrainType);
            ImageSequenceList? sequences = Resource.ImageSequenceList;
            return sequences is null ? Resource.ImageLibrary.ImageExist(index) : sequences.ItemOrNull(index) is not null;
        }
        else
        {
            return false;
        }
    }

    // ILTer.pas:126. Each terrain has its image at its own number, and no terrain has -1, in front of the library.
    public virtual int GetTerrainTypeImage(TerrainType? terrainType) => terrainType.ToOriginal();

    // No terrain is not an image row (docs/specs/deviations.md section 56). The image already on the
    // object stays.
    protected void ApplyStoredTerrainImage()
    {
        if (TerrainType.Value is { } terrain)
        {
            ImageIndex = GetTerrainTypeImage(terrain);
        }
    }

    // ILTer.pas:84. The terrain that the object takes where it has no image for the ground: a terrain, or Keep
    // for the first one with an image. Outside takes none, and the object does not fit there. The editor
    // searches in that case too.
    public virtual FootprintCell<TerrainType> ForceTerrainType(MapLevel mapLevel, int hexX, int hexY) => FootprintCell<TerrainType>.Outside;

    // ILTer.pas:107. Keep when no terrain has an image, and Outside when the object takes no terrain.
    public virtual FootprintCell<TerrainType> GetValidTerrainType(MapLevel mapLevel, int hexX, int hexY)
    {
        TerrainType mostFrequent = GetMostFrequentMapFieldTerrainType(mapLevel, hexX, hexY, defaultValue: null);
        if (ValidTerrainType(mostFrequent))
        {
            return mostFrequent;
        }

        FootprintCell<TerrainType> forced = ForceTerrainType(mapLevel, hexX, hexY);
        if ((!EditMode && !forced.IsCovered) || ValidTerrainType(forced.Value))
        {
            return forced;
        }

        for (int terrainNumber = 0, count = Resource.Engine.GamePack.TerrainTypes.Count; terrainNumber < count; terrainNumber++)
        {
            if (Map.TerrainType.FromOriginal(terrainNumber) is { } terrain && ValidTerrainType(terrain))
            {
                return terrain;
            }
        }

        return FootprintCell<TerrainType>.Keep;
    }

    public int ImageIndex { get; protected set; }

    // The answer of the object for each hexagon that it covers with a terrain. It is Keep until the object
    // stands on a map.
    public FootprintCell<TerrainType> TerrainType { get; protected set; } = FootprintCell<TerrainType>.Keep;

    public virtual void RestoreTerrain(MapFieldVisit visit) { }

    // True for a ground effect that a caster laid and that still runs, so a later change of the ground
    // ends it early. Player 0, the independents, is a caster as well (deviations.md section 125).
    protected static bool EndsEarly(PlayerId? caster, int? daysRemaining)
        => caster.NormalizeOptional() is { } player && daysRemaining > 0 && (player != PlayerId.Independent || !GateSwitches.EmulateOriginalBugs);
}

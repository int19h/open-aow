// Translated from Storms.pas.
using Aow.Engine.Nodes;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Draw.Animations;

// storm image library
public class BlastStorm(CustomNode? owner) : Storm(owner)
{
    private CustomImageLibrary? _stormImages;

    // The hexes the blast reaches. Storms.pas lines 298, 332, 335 and 370. The target highlight at line 365 draws one ring wider.
    private const int OuterRadius = 4;

    // Storms.pas lines 325 to 331. Each ring of the blast changes the terrain on its own frame.
    private const int FirstRingFrame = 8;
    private const int SecondRingFrame = 12;
    private const int ThirdRingFrame = 18;
    private const int OuterRingFrame = 22;

    // Storms.pas:338
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        // The storm has no images between its end and its removal.
        if (_stormImages is null)
        {
            return;
        }

        int frame = FrameCounter % _stormImages.Count;
        int hexY = HexY;
        (int x, int y) = HexGeometry.HexToPixel(HexX, hexY);
        LibraryImage stormImage = ImageDraw.Required(_stormImages, index: frame);
        x = x - (stormImage.Width >>> 1) + 10;
        y = y - (stormImage.Height >>> 1) - 42;
        stormImage.Show(x - pixelXSurface, y - pixelYSurface, lockedSurface);
    }

    // Storms.pas:358
    public override StormDamageInfo GetTargetDamageInfo(PlayerId? player, int x, int y, int mapLevel)
        => AbilityRules.RetrieveStormDamageInfo(player, storm: StormType(), x, y, mapLevel, innerRadius: 0, outerRadius: OuterRadius, engine: Engine);

    // Storms.pas:349
    public override void UpdateTargetSelection(TargetSelectionControl selection)
    {
        base.UpdateTargetSelection(selection);
        selection.HexNumbers.Clear();
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(OuterRadius + 1) - 1; i <= last; i++)
        {
            selection.HexNumbers.Add(0);
        }
    }

    // Storms.pas:276
    public override void InitializeStorm(PlayerId? player, int x, int y, int mapLevel)
    {
        Rect dimensions = default;
        base.InitializeStorm(player, x, y, mapLevel);
        string stormFileName = StormFileName();
        GameEngine engine = Engine;
        _stormImages = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: stormFileName);
        if (Visible)
        {
            // The game has the images of its storms.
            _stormImages!.LoadDiscardableImageData();
        }

        LibraryImage stormImage = ImageDraw.Required(_stormImages, index: 0);
        dimensions.Left = -(stormImage.Width >>> 1);
        dimensions.Right = stormImage.Width >>> 1;
        dimensions.Top = -(stormImage.Height >>> 1);
        dimensions.Bottom = stormImage.Height >>> 1;
        Dimensions = dimensions;
        StrategicMap strategicMap = engine.StrategicMap;
        _ = strategicMap.ValidateTerrainObservation(strategicMap.CurrentPlayer, x, y, mapLevel: mapLevel, radius: OuterRadius);
        StrategicMap engineStrategicMap = engine.StrategicMap;
        if (engineStrategicMap.CurrentPlayer == engineStrategicMap.SeatedPlayer || engineStrategicMap.TerrainVisible(x, y, mapLevel: mapLevel, radius: OuterRadius))
        {
            _ = AudioPlayback.PlaySample("SFX\\ATTACK\\STORMBIG.WAV");
        }

        _ = PlaceHex(engine.StrategicMap.MapContainer, x, y, mapLevel);
    }

    // Storms.pas:312
    public override bool UpdateStorm()
    {
        GameEngine engine = Engine;
        NewFrame();
        if (FrameCounter == FirstRingFrame)
        {
            int hexLevel = HexLevel;
            int hexY = HexY;
            int hexX = HexX;
            _ = engine.StrategicMap.ChangeTerrain(null, hexX, hexY, mapLevel: hexLevel, radius: 1, changeTerrain: ChangeStormTerrain, terrainChanged: StormTerrainChanged);
        }
        else
        {
            if (FrameCounter == SecondRingFrame)
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                _ = engine.StrategicMap.ChangeTerrain(null, hexX, hexY, mapLevel: hexLevel, radius: 2, changeTerrain: ChangeStormTerrain, terrainChanged: StormTerrainChanged);
            }
            else
            {
                if (FrameCounter == ThirdRingFrame)
                {
                    int hexLevel = HexLevel;
                    int hexY = HexY;
                    int hexX = HexX;
                    _ = engine.StrategicMap.ChangeTerrain(null, hexX, hexY, mapLevel: hexLevel, radius: 3, changeTerrain: ChangeStormTerrain, terrainChanged: StormTerrainChanged);
                }
                else
                {
                    if (FrameCounter == OuterRingFrame)
                    {
                        int hexLevel = HexLevel;
                        int hexY = HexY;
                        int hexX = HexX;
                        _ = engine.StrategicMap.ChangeTerrain(null, hexX, hexY, mapLevel: hexLevel, radius: OuterRadius, changeTerrain: ChangeStormTerrain, terrainChanged: StormTerrainChanged);
                    }
                }
            }
        }
        // A storm has its images from its start to its end.
        if (_stormImages!.Count == FrameCounter)
        {
            AbilityRules.TriggerStormDamage(mapLevel: HexLevel, y: HexY, x: HexX, storm: StormType(), innerRadius: 0, outerRadius: OuterRadius, player: engine.StrategicMap.CurrentPlayer, engine: engine);
            return false;
        }
        else
        {
            return true;
        }
    }

    // Storms.pas:331
    public override void FinalizeStorm()
    {
        // The storm draws nothing from its end until the map drops it.
        _stormImages = null;
        base.FinalizeStorm();
    }

    // Storms.pas:304
    public virtual TerrainType? ChangeStormTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType) => terrainType;

    // Storms.pas:308
    public virtual void StormTerrainChanged(MapField mapField, TerrainType? originalTerrainType, OverlayType? originalOverlayType)
    {
    }

    // Storms.pas:294
    public virtual string StormFileName() => "";

    // Storms.pas:299
    public virtual StormType StormType() => Magic.Spells.StormType.None;
}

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
public class LightningStorm(CustomNode? owner) : Storm(owner)
{
    public new const int ClassId = 135_739;

    private CustomImageLibrary? _stormImages;

    // The hexes the strike shows and reveals. Storms.pas lines 465 and 494.
    private const int ShownRadius = 2;

    // Storms.pas:429
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        // The storm has no images between its end and its removal.
        if (_stormImages is null)
        {
            return;
        }

        int frame = FrameCounter % _stormImages.Count;
        if (ImageDraw.OptionalSlot(_stormImages, index: frame) is { } stormImage)
        {
            int hexY = HexY;
            (int x, int y) = HexGeometry.HexToPixel(HexX, hexY);
            x = x - (stormImage.Width >>> 1) + 20;
            y = y - stormImage.Height + 32 + 40;
            stormImage.Show(x - pixelXSurface, y - pixelYSurface, lockedSurface);
        }
    }

    // Storms.pas:487
    public override StormDamageInfo GetTargetDamageInfo(PlayerId? player, int x, int y, int mapLevel)
        => AbilityRules.RetrieveStormDamageInfo(player, storm: StormType.Lightning, x, y, mapLevel, innerRadius: 0, outerRadius: 1, engine: Engine);

    // Storms.pas:478
    public override void UpdateTargetSelection(TargetSelectionControl selection)
    {
        base.UpdateTargetSelection(selection);
        GameEngine engine = Engine;
        // { Original adds to the map selection, without clearing its existing hexes. }
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(ShownRadius) - 1; i <= last; i++)
        {
            engine.StrategicMap.TargetSelection.HexNumbers.Add(0);
        }
    }

    // Storms.pas:443
    public override void InitializeStorm(PlayerId? player, int x, int y, int mapLevel)
    {
        Rect dimensions = default;
        base.InitializeStorm(player, x, y, mapLevel);
        GameEngine engine = Engine;
        _stormImages = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "EFFECTS\\LIGHTN.ILB");
        if (Visible)
        {
            // The game has the images of its storms.
            _stormImages!.LoadDiscardableImageData();
        }

        LibraryImage stormImage = ImageDraw.Required(_stormImages, index: 0);
        dimensions.Left = -(stormImage.Width >>> 1);
        dimensions.Right = stormImage.Width >>> 1;
        dimensions.Top = -stormImage.Height + 32;
        dimensions.Bottom = 32;
        Dimensions = dimensions;
        StrategicMap strategicMap = engine.StrategicMap;
        _ = strategicMap.ValidateTerrainObservation(strategicMap.CurrentPlayer, x, y, mapLevel: mapLevel, radius: ShownRadius);
        _ = PlaceHex(engine.StrategicMap.MapContainer, x, y, mapLevel);
    }

    // Storms.pas:466
    public override bool UpdateStorm()
    {
        NewFrame();
        // A storm has its images from its start to its end.
        if (_stormImages!.GetSafe(FrameCounter) is not null)
        {
            _ = AudioPlayback.PlaySample("SFX\\ATTACK\\LIGHTNG.WAV");
        }
        if (_stormImages.Count == FrameCounter)
        {
            GameEngine engine = Engine!;
            AbilityRules.TriggerStormDamage(mapLevel: HexLevel, y: HexY, storm: StormType.Lightning, x: HexX, innerRadius: 0, outerRadius: 1, player: engine.StrategicMap.CurrentPlayer, engine: engine);
            return false;
        }
        else
        {
            return true;
        }
    }

    // Storms.pas:459
    public override void FinalizeStorm()
    {
        // The storm draws nothing from its end until the map drops it.
        _stormImages = null;
        base.FinalizeStorm();
    }

    // Storms.pas:424
    public override string Name() => AbilityRules.TranslateResourceString(Engine, text: GameTables.LightningStormText);

}

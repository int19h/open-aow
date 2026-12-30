// Translated from Storms.pas.
using Aow.Engine.Collections;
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

public class FireStorm(CustomNode? owner) : Storm(owner)
{
    // Storms.pas:517
    public new const int ClassId = 135_742;

    // The hexes the fire reaches. The target highlight draws one ring wider. Storms.pas lines 565, 587, 599 and 610.
    private const int Reach = 2;

    // Storms.pas line 585. Damage and the terrain change run on this frame.
    private const int DamageFrame = 20;

    // Storms.pas line 597. The explosion sample plays when the sequence reaches this frame.
    private const int ExplosionSoundFrame = 1;

    // Storms.pas:527
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int hexY = HexY;
        (int x, int y) = HexGeometry.HexToPixel(HexX, hexY);
        x = x - pixelXSurface + 8;
        y -= pixelYSurface;
        ImageSequence? sequence = Engine.GamePack.ImageSequences.ItemOrNull(0);
        while (sequence is not null)
        {
            int frame = sequence.GetUnloopedFrameIndex(FrameCounter);
            if (frame != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: frame) is { } drawnImage)
            {
                drawnImage.Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
            }

            sequence = sequence.Next;
        }
    }

    // Storms.pas:603
    public override StormDamageInfo GetTargetDamageInfo(PlayerId? player, int x, int y, int mapLevel)
        => AbilityRules.RetrieveStormDamageInfo(player, storm: StormType.Fire, x, y, mapLevel, innerRadius: 0, outerRadius: Reach, engine: Engine);

    // Storms.pas:594
    public override void UpdateTargetSelection(TargetSelectionControl selection)
    {
        base.UpdateTargetSelection(selection);
        GameEngine engine = Engine;
        // { Original adds to the map selection, without clearing its existing hexes. }
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(Reach + 1) - 1; i <= last; i++)
        {
            engine.StrategicMap.TargetSelection.HexNumbers.Add(0);
        }
    }

    // Storms.pas:545
    public override void InitializeStorm(PlayerId? player, int x, int y, int mapLevel)
    {
        Rect dimensions = default;
        base.InitializeStorm(player, x, y, mapLevel);
        dimensions.Left = -80;
        dimensions.Right = 96;
        dimensions.Top = -80;
        dimensions.Bottom = 96;
        Dimensions = dimensions;
        GameEngine engine = Engine;
        StrategicMap strategicMap = engine.StrategicMap;
        _ = strategicMap.ValidateTerrainObservation(strategicMap.CurrentPlayer, x, y, mapLevel: mapLevel, radius: Reach);
        _ = PlaceHex(engine.StrategicMap.MapContainer, x, y, mapLevel);
    }

    // Storms.pas:569
    public override bool UpdateStorm()
    {
        GameEngine engine = Engine;
        NewFrame();
        if (FrameCounter == DamageFrame)
        {
            AbilityRules.TriggerStormDamage(mapLevel: HexLevel, y: HexY, storm: StormType.Fire, x: HexX, innerRadius: 0, outerRadius: Reach, player: engine.StrategicMap.CurrentPlayer, engine: engine);
            int hexLevel = HexLevel;
            int hexY = HexY;
            int hexX = HexX;
            _ = engine.StrategicMap.ChangeTerrain(this, hexX, hexY, mapLevel: hexLevel, radius: Reach, changeTerrain: ChangeStormTerrain, terrainChanged: null);
        }

        ImageSequence? sequence = engine.GamePack.ImageSequences.ItemOrNull(0);
        int frame = -1;
        while (sequence is not null && frame == -1)
        {
            frame = sequence.GetUnloopedFrameIndex(FrameCounter);
            sequence = sequence.Next;
        }

        if (frame == ExplosionSoundFrame)
        {
            StrategicMap strategicMap = engine.StrategicMap;
            bool isVisible = strategicMap.CurrentPlayer == strategicMap.SeatedPlayer;
            if (!isVisible)
            {
                int hexLevel = HexLevel;
                int hexY = HexY;
                int hexX = HexX;
                isVisible = strategicMap.TerrainVisible(hexX, hexY, mapLevel: hexLevel, radius: Reach);
            }

            if (isVisible)
            {
                // The sample is presentation: it comes from the sound generator (issue 417).
                int random = SoundRandom.Pick(AbilityRules.ExplosionSfx.Length);
                _ = AudioPlayback.PlaySample(AbilityRules.ExplosionSfx[random]);
            }
        }

        return frame != -1;
    }

    // Storms.pas:564
    public TerrainType? ChangeStormTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
        => terrainType == TerrainType.Ice ? TerrainType.Water : terrainType;

    // Storms.pas:522
    public override string Name() => AbilityRules.TranslateResourceString(Engine, text: GameTables.FireStormText);
}

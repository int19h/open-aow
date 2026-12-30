// Translated from Storms.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Draw.Animations;

// poison cloud resource
public class PestilenceStorm(CustomNode? owner) : Storm(owner)
{
    public new const int ClassId = 135_745;

    // The hexes the pestilence reaches. The target highlight draws one ring wider. Storms.pas lines 689, 690, 732 and 737.
    private const int Reach = 2;

    // InitializeStorm sets it before the storm is on the map.
    private PoisonCloud.Resource _cloudResource = null!;

    // Storms.pas:644
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int hexY = HexY;
        (int x, int y) = HexGeometry.HexToPixel(HexX, hexY);
        x = x - pixelXSurface + 8;
        y -= pixelYSurface;
        // The resource of a cloud has its images.
        ImageSequence? sequence = _cloudResource.ImageSequenceList!.ItemOrNull(0);
        while (sequence is not null)
        {
            int frame = sequence.GetUnloopedFrameIndex(FrameCounter);
            if (frame != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: frame) is { } drawnImage)
            {
                int blend = sequence.TotalSequenceFrames;
                // Storms.pas lines 669 to 670. The shadow table is one entry per percentage, so the full blend is its last entry.
                int fullBlend = GraphicsState.ShadowBlendTable.Lookup.Length - 1;
                blend = blend != 0 ? FrameCounter * fullBlend / blend : fullBlend;
                drawnImage.ShowBlended(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface, table: GraphicsState.ShadowBlendTable.LookupTables[blend]);
            }

            sequence = sequence.Next;
        }
    }

    // Storms.pas:725
    public override StormDamageInfo GetTargetDamageInfo(PlayerId? player, int x, int y, int mapLevel)
        => AbilityRules.RetrieveStormDamageInfo(player, storm: StormType.Pestilence, x, y, mapLevel, innerRadius: 0, outerRadius: Reach, engine: Engine);

    // Storms.pas:716
    public override void UpdateTargetSelection(TargetSelectionControl selection)
    {
        base.UpdateTargetSelection(selection);
        GameEngine engine = Engine;
        // { Original adds to the map selection without clearing its existing hexes. }
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(Reach + 1) - 1; i <= last; i++)
        {
            engine.StrategicMap.TargetSelection.HexNumbers.Add(0);
        }
    }

    // Storms.pas:668
    public override void InitializeStorm(PlayerId? player, int x, int y, int mapLevel)
    {
        Rect dimensions = default;
        GameEngine engine = Engine;
        // The game set has the resource of the poison cloud.
        _cloudResource = engine.GamePack.MapObjectResourceList.FindChild<PoisonCloud.Resource>(PoisonCloud.Resource.ClassId)!;
        base.InitializeStorm(player, x, y, mapLevel);
        dimensions.Left = -80;
        dimensions.Right = 96;
        dimensions.Top = -80;
        dimensions.Bottom = 96;
        Dimensions = dimensions;
        StrategicMap strategicMap = engine.StrategicMap;
        _ = strategicMap.ValidateTerrainObservation(strategicMap.CurrentPlayer, x, y, mapLevel: mapLevel, radius: Reach);
        StrategicMap engineStrategicMap = engine.StrategicMap;
        if (engineStrategicMap.CurrentPlayer == engineStrategicMap.SeatedPlayer || engineStrategicMap.TerrainVisible(x, y, mapLevel: mapLevel, radius: Reach))
        {
            _ = engine.GamePack.SpellControl[SpellId.Pestilence].CastSounds.Play(0);
        }

        _ = PlaceHex(engine.StrategicMap.MapContainer, x, y, mapLevel);
    }

    // Storms.pas:690
    public override bool UpdateStorm()
    {
        NewFrame();
        // The resource of a cloud has its images.
        ImageSequence? sequence = _cloudResource.ImageSequenceList!.ItemOrNull(0);
        int frame = -1;
        while (sequence is not null && frame == -1)
        {
            frame = sequence.GetUnloopedFrameIndex(FrameCounter);
            sequence = sequence.Next;
        }
        if (frame == -1)
        {
            PoisonCloud cloud = _cloudResource.CreateResourceUser<PoisonCloud>();
            cloud.TurnsRemaining = 3;
            StrategicMap strategicMap = Engine.StrategicMap;
            cloud.Player = strategicMap.CurrentPlayer;
            int hexLevel = HexLevel;
            int hexY = HexY;
            int hexX = HexX;
            if (strategicMap.PlaceHex(cloud, hexX, hexY, mapLevel: hexLevel))
            {
                cloud.TriggerDamage();
            }
            else
            {
                cloud.Dispose();
            }

            return false;
        }
        else
        {
            return true;
        }
    }

    // Storms.pas:639
    public override string Name() => AbilityRules.TranslateResourceString(Engine, text: GameTables.PestilenceStormText);
}

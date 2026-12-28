// Translated from Mountain.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.World.Terrain;

// Mode, Player, Duration, OriginalOverlay
public class RaisedMountain(CustomNode? owner) : ImageLibraryTerrainMapObject(owner), ITurnCycle
{

    // Mountain.pas:178
    public new const int ClassId = 131_434;

    public RaisedMountainModes Mode { get; set; }

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    // Null stays for ever, as the 0 of a new object does.
    public int? Duration { get; set; } = 0;
    // The overlay of the field before the spell. Null when it had none. The original starts with the overlay 0.
    public OverlayType? OriginalOverlay { get; set; } = OverlayType.Mountain;

    // Mountain.pas:181
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer("Player", value: Player, fallback: -1, width: IdWidth.SByte);
        Duration = CountDomain.Duration(persister, field: "Duration", value: Duration, objectName: "RaisedMountain");
        OriginalOverlay = persister.KeptOverlay("OriginalOverlay", value: OriginalOverlay, objectName: nameof(RaisedMountain));
    }

    // Mountain.pas:210
    public virtual void StartTurnAfterChildren(PlayerId? player) => NewTurn(player ?? PlayerId.FromInt32(PlayerId.NoneValue));

    // Mountain.pas:223
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (!Mode.Contains(RaisedMountainModes.Raising))
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
    }

    public override void RestoreTerrain(MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            RestoreTerrain();
        }
    }

    // Mountain.pas:189
    public void RestoreTerrain()
    {
        MapField field = Owner;
        OverlayType? overlay = OriginalOverlay;
        Dispose();
        // The original asks "above 0", so the overlay 0, a mountain, does not come back either.
        if (overlay is { } kept and not OverlayType.Mountain)
        {
            GetEngine().StrategicMap.PlaceTerrain(field.HexX, field.HexY, mapLevel: field.HexLevel, terrainType: field.TryGetTerrain(), overlayType: kept);
        }
    }

    // Mountain.pas:201
    public void NewTurn(PlayerId player)
    {
        if (player == Player && Duration is { } days && days > 0)
        {
            Duration = CountDomain.StepDownSigned(days);
            if (Duration == 0)
            {
                RestoreTerrain();
            }
        }
    }

    // Mountain.pas:228
    public void ShowRaiseTerrainAnimation(Animation animation, int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int hexLevel = animation.HexLevel;
        int hexY = animation.HexY;
        int hexX = animation.HexX;
        StrategicMap strategicMap = GetEngine().StrategicMap;
        MapField field = strategicMap.MapContainer.GetField(hexX, hexY, hexLevel);
        // { Original tests the base mountain ID, although this object is raised terrain. }
        if (this == field.FindOwnedChild(MountainMapObject.ClassId) && animation.FrameCounter == 0)
        {
            bool isWatched = PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) == animation.Tag;
            if (!isWatched)
            {
                int hexLevel2 = HexLevel;
                int hexY2 = HexY;
                int hexX2 = HexX;
                isWatched = strategicMap.WatchingTerrain(hexX2, hexY2, mapLevel: hexLevel2, radius: 0);
            }

            if (isWatched)
            {
                _ = GetEngine().GamePack.SpellControl[SpellId.RaiseTerrain].CastSounds.Play(0);
            }
        }
    }

    // Mountain.pas:240
    public void NewFrameRaiseTerrainAnimation(Animation animation, int frameCounter)
    {
        int hexLevel = animation.HexLevel;
        int hexY = animation.HexY;
        int hexX = animation.HexX;
        MapField field = GetEngine().StrategicMap.MapContainer.GetField(hexX, hexY, hexLevel);
        if (field.FindOwnedChild(ClassId) == this && frameCounter == 9)
        {
            Mode &= ~RaisedMountainModes.Raising;
        }
    }

    public new class Resource(CustomNode? owner) : ImageLibraryTerrainMapObjectResource(owner)
    {

        // Mountain.pas:249
        public new const int ClassId = 131_435;

        // Mountain.pas:255
        public override int ResourceUserClassId() => RaisedMountain.ClassId;

        // Mountain.pas:252
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(GetEngine(), text: s_raisedMountainText);

        private static readonly string s_raisedMountainText = "Raised Mountain";

    }
}

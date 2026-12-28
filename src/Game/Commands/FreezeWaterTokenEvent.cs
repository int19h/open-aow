// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Commands;

public class FreezeWaterTokenEvent(CustomNode? owner) : GlobalTargetSpellTokenEvent(owner)
{
    public new const int ClassId = 135_939;

    // GlobalTargetSpells.pas:679
    public override bool Process(Troop source, int executeCount)
    {
        _ = base.Process(source, executeCount);
        _ = GetEngine().StrategicMap.ValidateTerrainObservation(source.Player, Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        if (strategicMap.TerrainVisible(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
        {
            TwinkleAnimation twinkle = new(null) { Holder = CreationHolder() };
            twinkle.Setup(GetEngine().GamePack.SpellControl[SpellId.FreezeWater].CastImages.ImageSequences[0], mode: TwinkleModes.Expand, count: 100, radius: 64, duration: 50, startDelay: 30);
            _ = strategicMap.PlaceHex(twinkle, Location.X, Location.Y, mapLevel: Location.MapLevel);
        }

        // Use the map's seated player.
        StrategicMap engineStrategicMap = GetEngine().StrategicMap;
        if (engineStrategicMap.SeatedPlayer == source.Player || engineStrategicMap.WatchingTerrain(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
        {
            _ = GetEngine().GamePack.SpellControl[SpellId.FreezeWater].CastSounds.Play(0);
        }

        _ = GetEngine().StrategicMap.ChangeTerrain(null, Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 1, changeTerrain: ChangeTerrain, terrainChanged: TerrainChanged);
        GetEngine().GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
        // The original event result is zero.
        return false;
    }

    // GlobalTargetSpells.pas:641
    public TerrainType? ChangeTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
    {
        if (mapField.GetArmyHexSprite() is null)
        {
            if (terrainType == TerrainType.Water)
            {
                terrainType = TerrainType.Ice;
            }
            else
            {
                if (terrainType == TerrainType.UndergroundWater)
                {
                    terrainType = TerrainType.UndergroundIce;
                }
                else
                {
                    if (terrainType is TerrainType.Ice or TerrainType.UndergroundIce)
                    {
                        FrozenWaterHexSprite? ice = mapField.FindOwnedHexSprite<FrozenWaterHexSprite>();
                        if (ice is not null)
                        {
                            ice.DaysRemaining = CountDomain.FitSignedDuration(((GetEngine().StrategicMap.Random(11) - 5) / 5) + 3);
                            ice.CasterPlayer = PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(EventPlayerIndex));
                        }
                    }
                }
            }
        }

        return terrainType;
    }

    // GlobalTargetSpells.pas:661
    public void TerrainChanged(MapField mapField, TerrainType? originalTerrainType, OverlayType? originalOverlayType)
    {
        if (mapField.TryGetTerrain() is TerrainType.Ice or TerrainType.UndergroundIce && originalTerrainType is not (TerrainType.Ice or TerrainType.UndergroundIce))
        {
            FrozenWaterHexSprite? ice = mapField.FindOwnedHexSprite<FrozenWaterHexSprite>();
            if (ice is null)
            {
                ice = new FrozenWaterHexSprite(null) { Holder = CreationHolder() };
                _ = GetEngine().StrategicMap.PlaceHex(ice, mapField.HexX, mapField.HexY, mapLevel: mapField.HexLevel);
            }

            ice.DaysRemaining = CountDomain.FitSignedDuration(((GetEngine().StrategicMap.Random(11) - 5) / 5) + 3);
            ice.CasterPlayer = PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(EventPlayerIndex));
        }
    }
}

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
        _ = Engine.StrategicMap.ValidateTerrainObservation(source.Player, Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2);
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.TerrainVisible(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
        {
            TwinkleAnimation twinkle = new(null) { Holder = CreationHolder() };
            twinkle.Setup(Engine.GamePack.SpellControl[SpellId.FreezeWater].CastImages.ImageSequences[0], mode: TwinkleModes.Expand, count: 100, radius: 64, duration: 50, startDelay: 30);
            _ = strategicMap.PlaceHex(twinkle, Location.X, Location.Y, mapLevel: Location.MapLevel);
        }

        // Use the map's seated player.
        StrategicMap engineStrategicMap = Engine.StrategicMap;
        if (engineStrategicMap.SeatedPlayer == source.Player || engineStrategicMap.WatchingTerrain(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
        {
            _ = Engine.GamePack.SpellControl[SpellId.FreezeWater].CastSounds.Play(0);
        }

        _ = Engine.StrategicMap.ChangeTerrain(null, Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 1, changeTerrain: ChangeTerrain, terrainChanged: TerrainChanged);
        Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
        // The original event result is zero.
        return false;
    }

    // The original stores the player as a signed byte.
    private PlayerId? Caster => PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(EventPlayerIndex));

    // GlobalTargetSpells.pas:641
    public TerrainType? ChangeTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
    {
        // Water under an army stays water.
        if (mapField.FindArmyHexSprite() is not null)
        {
            return terrainType;
        }

        if (terrainType == TerrainType.Water)
        {
            return TerrainType.Ice;
        }

        if (terrainType == TerrainType.UndergroundWater)
        {
            return TerrainType.UndergroundIce;
        }

        if (terrainType.IsFrozenWater)
        {
            mapField.FindOwnedHexSprite<FrozenWaterHexSprite>()?.Renew(days: FrozenWaterHexSprite.RollSpellDays(Engine.StrategicMap), caster: Caster);
        }

        return terrainType;
    }

    // GlobalTargetSpells.pas:661
    public void TerrainChanged(MapField mapField, TerrainType? originalTerrainType, OverlayType? originalOverlayType)
        => FrozenWaterHexSprite.OfNewIce(mapField, originalTerrain: originalTerrainType, creator: this)
            ?.Renew(days: FrozenWaterHexSprite.RollSpellDays(Engine.StrategicMap), caster: Caster);
}

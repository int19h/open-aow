// Translated from Storms.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

using Aow.Game.World.Map;

namespace Aow.Game.Draw.Animations;

public class IceStorm(CustomNode? owner) : BlastStorm(owner)
{

    // Storms.pas:363
    public new const int ClassId = 135_738;

    // Storms.pas:390
    public override TerrainType? ChangeStormTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
    {
        if (terrainType == TerrainType.Water)
        {
            return TerrainType.Ice;
        }

        // The storm makes snow of everything but ice. That holds for the ice and the water below the surface too, as in
        // the original.
        if (terrainType != TerrainType.Ice)
        {
            return TerrainType.Snow;
        }

        mapField.FindOwnedHexSprite<FrozenWaterHexSprite>()?.Renew(days: FrozenWaterHexSprite.RollSpellDays(Engine.StrategicMap), caster: Player);
        return terrainType;
    }

    // Storms.pas:373
    public override void StormTerrainChanged(MapField mapField, TerrainType? originalTerrainType, OverlayType? originalOverlayType)
        => FrozenWaterHexSprite.OfNewIce(mapField, originalTerrain: originalTerrainType, creator: this)
            ?.Renew(days: FrozenWaterHexSprite.RollSpellDays(Engine.StrategicMap), caster: Player);

    // Storms.pas:409
    public override string StormFileName() => "EFFECTS\\STORM1.ILB";

    // Storms.pas:414
    public override StormType StormType() => Magic.Spells.StormType.Ice;

    // Storms.pas:368
    public override string Name() => AbilityRules.TranslateResourceString(Engine, text: GameTables.IceStormText);

}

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

    // Storms.pas lines 395 and 412. The roll covers eleven values and the division maps it onto one day either side of the base.
    private const int BaseFreezeDays = 3;
    private const int FreezeRollSpan = 11;
    private const int FreezeRollCenter = 5;
    private const int FreezeDayBand = 5;

    // Storms.pas:390
    public override TerrainType? ChangeStormTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
    {
        // { Original sends terrain 13 to the default branch before the ice refresh test. }
        if (terrainType == TerrainType.Water)
        {
            terrainType = TerrainType.Ice;
        }
        else
        {
            if (terrainType != TerrainType.Ice)
            {
                terrainType = TerrainType.Snow;
            }
            else
            {
                if (terrainType is TerrainType.Ice or TerrainType.UndergroundIce)
                {
                    FrozenWaterHexSprite? ice = mapField.FindOwnedHexSprite<FrozenWaterHexSprite>();
                    if (ice is not null)
                    {
                        ice.DaysRemaining = CountDomain.FitSignedDuration(BaseFreezeDays + ((Engine.StrategicMap.Random(FreezeRollSpan) - FreezeRollCenter) / FreezeDayBand));
                        ice.CasterPlayer = Player;
                    }
                }
            }
        }

        return terrainType;
    }

    // Storms.pas:373
    public override void StormTerrainChanged(MapField mapField, TerrainType? originalTerrainType, OverlayType? originalOverlayType)
    {
        if (mapField.TryGetTerrain() is TerrainType.Ice or TerrainType.UndergroundIce && originalTerrainType is not (TerrainType.Ice or TerrainType.UndergroundIce))
        {
            FrozenWaterHexSprite? ice = mapField.FindOwnedHexSprite<FrozenWaterHexSprite>();
            GameEngine engine = Engine;
            if (ice is null)
            {
                ice = new FrozenWaterHexSprite(null) { Holder = CreationHolder() };
                _ = engine.StrategicMap.PlaceHex(ice, mapField.HexX, mapField.HexY, mapLevel: mapField.HexLevel);
            }

            ice.DaysRemaining = CountDomain.FitSignedDuration(BaseFreezeDays + ((engine.StrategicMap.Random(FreezeRollSpan) - FreezeRollCenter) / FreezeDayBand));
            ice.CasterPlayer = Player;
        }
    }

    // Storms.pas:409
    public override string StormFileName() => "EFFECTS\\STORM1.ILB";

    // Storms.pas:414
    public override StormType StormType() => Magic.Spells.StormType.Ice;

    // Storms.pas:368
    public override string Name() => AbilityRules.TranslateResourceString(Engine, text: GameTables.IceStormText);

}

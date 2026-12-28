// Translated from Storms.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

using Aow.Game.World.Map;

namespace Aow.Game.Draw.Animations;

public class DeathStorm(CustomNode? owner) : BlastStorm(owner)
{

    // Storms.pas:492
    public new const int ClassId = 135_741;

    // Storms.pas:502
    public override TerrainType? ChangeStormTerrain(MapField mapField, TerrainType? terrainType, OverlayType? overlayType)
        => terrainType is not (TerrainType.Water or TerrainType.Ice) ? TerrainType.Wasteland : terrainType;

    // Storms.pas:507
    public override string StormFileName() => "EFFECTS\\STORMD.ILB";

    // Storms.pas:512
    public override StormType StormType() => Magic.Spells.StormType.Death;

    // Storms.pas:497
    public override string Name() => AbilityRules.TranslateResourceString(GetEngine(), text: GameTables.DeathStormText);

}

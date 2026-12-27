// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

using Aow.Game.World.Structures;

namespace Aow.Game.World;

public class BuildRoadsControl(CustomNode? owner) : ConstructionControl(owner)
{

    // AoWAb.PAS:5458
    public override (string Text, int Gold, int Days) GetInfo(Troop troop)
    {
        string text = AbilityRules.TranslateResourceString(GetEngine(), S: s_buildRoadText);
        int gold = 0;
        int days = 0;
        return (text, gold, days);
    }

    // AoWAb.PAS:5464
    public override Verdict CanConstruct(Troop troop)
    {
        MapCoordinate location = troop.GetLocation();
        _ = location.X;
        _ = location.Y;
        int mapLevel = location.MapLevel;
        if (mapLevel == 0)
        {
            return base.CanConstruct(troop);
        }
        else
        {
            string roads = AbilityRules.TranslateResourceString(GetEngine(), S: s_roadsText);
            return new Verdict.Refused(AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.CannotBuildUndergroundFormat), arguments: [roads]));
        }
    }

    // AoWAb.PAS:5476
    public override bool Construct(Troop troop)
    {
        if (CanConstruct(troop).IsAllowed)
        {
            GetEngine().StrategicMap.SelectedArmy.SelectBuildRoad(troop);
            return true;
        }
        else
        {
            return false;
        }
    }

    // AoWAb.PAS:5454
    public override int Id() => 2;

    private static readonly string s_buildRoadText = "Build Roads";
    private static readonly string s_roadsText = "Roads";

}

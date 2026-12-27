// Translated from Tower.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

using Aow.Rtl;

namespace Aow.Game.World.Structures;

public class TowerConstructionControl(CustomNode? owner) : StructureConstructionControl(owner)
{

    // Tower.pas:139
    public override void GetInfo(Troop troop, out string text, out int gold, out int days)
    {
        string tower = AbilityRules.TranslateResourceString(GetEngine(), S: GameText.TowerText);
        text = DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.BuildFormat), args: [tower]);
        gold = 50;
        days = 2;
    }

    // Tower.pas:146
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
            string tower = AbilityRules.TranslateResourceString(GetEngine(), S: GameText.TowerText);
            return new Verdict.Refused(DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.CannotBuildUndergroundFormat), args: [tower]));
        }
    }

    // Tower.pas:133
    public override StructureResource? StructureResource(Troop troop) => GetEngine().GamePack.MapObjectResourceList.FindChild<StructureResource>(Tower.Resource.ClassId);

    // Tower.pas:130
    public override int Id() => 3;

}

// Translated from Tower.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

using Aow.Rtl;

namespace Aow.Game.World.Structures;

public class TowerConstructionControl(CustomNode? owner) : StructureConstructionControl(owner)
{

    // Tower.pas:139
    public override (string Text, int Gold, int Days) GetInfo(Troop troop)
    {
        string tower = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.TowerText);
        string text = DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.BuildFormat), args: [tower]);
        return (text, Gold: 50, Days: 2);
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
            string tower = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.TowerText);
            return new Verdict.Refused(DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.CannotBuildUndergroundFormat), args: [tower]));
        }
    }

    // Tower.pas:133
    public override StructureResource? StructureResource(Troop troop) => GetEngine().GamePack.MapObjectResourceList.FindChild<StructureResource>(Tower.Resource.ClassId);

    // Tower.pas:130
    public override int Id() => 3;

}

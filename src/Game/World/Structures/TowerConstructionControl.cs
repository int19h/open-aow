// Translated from Tower.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.World.Structures;

public class TowerConstructionControl(CustomNode? owner) : StructureConstructionControl(owner)
{

    // Tower.pas:139
    public override (string Text, int Gold, int Days) GetInfo(Troop troop)
    {
        string tower = AbilityRules.TranslateResourceString(Engine, text: GameText.TowerText);
        string text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.BuildFormat), arguments: [tower]);
        return (text, Gold: 50, Days: 2);
    }

    // Tower.pas:146
    public override Verdict CanConstruct(Troop troop)
    {
        MapCoordinate location = troop.Location;
        _ = location.X;
        _ = location.Y;
        int mapLevel = location.MapLevel;
        if (mapLevel == 0)
        {
            return base.CanConstruct(troop);
        }
        else
        {
            string tower = AbilityRules.TranslateResourceString(Engine, text: GameText.TowerText);
            return new Verdict.Refused(AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CannotBuildUndergroundFormat), arguments: [tower]));
        }
    }

    // Tower.pas:133
    public override StructureResource? StructureResource(Troop troop) => Engine.GamePack.MapObjectResourceList.FindChild<StructureResource>(Tower.Resource.ClassId);

    // Tower.pas:130
    public override int Id() => 3;

}

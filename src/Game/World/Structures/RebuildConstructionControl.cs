// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.World.Structures;

// { Interface declaration run owned by P4. }
public class RebuildConstructionControl(CustomNode? owner) : ConstructionControl(owner)
{

    // AoWAb.PAS:5404
    public Structure? GetStructure(Troop troop)
    {
        MapCoordinate location = troop.GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        Structure? result = GetEngine().StrategicMap.MapContainer.GetField(x, y, mapLevel).FindNoneTransparentHexSprite<Structure>();
        if (result is not null)
        {
            if (!result.GetRazed() || result.Building)
            {
                return null;
            }
        }

        return result;
    }

    // AoWAb.PAS:5413
    public override void GetInfo(Troop troop, out string text, out int gold, out int days)
    {
        Structure? structure = GetStructure(troop);
        if (structure is not null)
        {
            string editName = structure.EditName();
            text = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: s_rebuildFormat), arguments: [editName]);
            (gold, days) = structure.GetRebuildInfo();
        }
        else
        {
            string structureLocal = AbilityRules.TranslateResourceString(GetEngine(), S: GameText.StructureText);
            text = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: s_rebuildFormat), arguments: [structureLocal]);
            gold = 0;
            days = 0;
        }
    }

    // AoWAb.PAS:5430
    public override Verdict CanConstruct(Troop troop)
        => GetStructure(troop) is not null
            ? base.CanConstruct(troop)
            : new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), S: s_noRazedStructuresText));

    // AoWAb.PAS:5439
    // CanConstruct has found the structure.
    public override bool Construct(Troop troop) => CanConstruct(troop).IsAllowed && GetStructure(troop)!.Rebuild(troop);

    // AoWAb.PAS:5400
    public override int Id() => 1;

    private static readonly string s_rebuildFormat = "Rebuild %s";
    private static readonly string s_noRazedStructuresText = "No razed structure found";

}

// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Magic.Abilities.Passive;

// (name, ID, selection types, ability type.)
public class LiquidFormEnchantment : UnitEnchantmentAbility
{
    // PassiveAb.pas:1396. The priority before the unit level and the leader adjustment.
    private const int LiquidFormUpkeep = 300;

    // PassiveAb.pas:1357
    public LiquidFormEnchantment(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.LiquidForm) => AbilityName = AbilityRules.TranslateResourceString(Engine, text: GameText.LiquidFormText);

    // PassiveAb.pas:1364
    public override bool Remove(AbilityOwner owner)
    {
        bool result = base.Remove(owner);
        if (result && owner is Troop troop && owner.Owner is Army army)
        {
            MapCoordinate location = troop.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            if (location.IsPlaced)
            {
                MapField mapField = troop.Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel);
                army.ValidateTerrain(terrainType: mapField.TerrainNumber, overlayType: mapField.OverlayType.ToOriginal());
            }
        }

        return result;
    }

    // PassiveAb.pas:1378
    public override int GetAIUpkeepPriority(AbilityOwner owner)
    {
        if (owner is not Troop troop)
        {
            return 0;
        }

        int result = troop.UnitLevel + LiquidFormUpkeep;
        if (troop is Leader)
        {
            result += LeaderUpkeepAdjustment;
        }

        return result;
    }
}

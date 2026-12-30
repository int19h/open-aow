// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities.Passive;

// (name, ID, selection types, ability type.)
public class DarkGiftEnchantment : UnitEnchantmentAbility
{
    // PassiveAb.pas:1249
    public DarkGiftEnchantment(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.DarkGift) => AbilityName = AbilityRules.TranslateResourceString(Engine, text: GameText.DarkGiftText);

    // PassiveAb.pas:1256
    public override int GetDamage(AbilityOwner? owner) => 1;

    // PassiveAb.pas:1261
    public override int GetAIUpkeepPriority(AbilityOwner owner)
    {
        if (owner is not Troop troop)
        {
            return 0;
        }

        int result = troop.UnitLevel + CommonEnchantmentUpkeep;
        if (troop is Leader)
        {
            result += LeaderUpkeepAdjustment;
        }

        return result;
    }
}

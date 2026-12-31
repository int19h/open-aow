// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities.Passive;

// inherited name, ability ID, selection types, ability type
public class BlessedEnchantment : UnitEnchantmentAbility
{
    // PassiveAb.pas:1211
    public BlessedEnchantment(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Blessed) => AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_blessedText);

    // PassiveAb.pas:1219
    public override int GetDefense(AbilityOwner? owner) => 1;

    // PassiveAb.pas:1225
    public override int GetResistance(AbilityOwner? owner) => 1;

    // PassiveAb.pas:1231
    public override string GetSourceName(AbilityOwner owner)
    {
        // { Original assumes the ability data and enchantment exist. }
        UnitEnchantmentAbilityData unitEnchantmentAbilityData = owner.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId);
        return unitEnchantmentAbilityData.Enchantment.Source == Enchantment.MasterySource
            ? AbilityRules.TranslateResourceString(Engine, text: GameText.LifeMasteryText)
            : base.GetSourceName(owner);
    }

    // PassiveAb.pas:1242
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

    private static readonly string s_blessedText = "Blessed";
}

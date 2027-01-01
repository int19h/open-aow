// Translated from UnitSpells.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.Magic.Spells;

public class CosmagicSurgery : UnitSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Other;

    // UnitSpells.pas:901
    public CosmagicSurgery(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.CosmagicSurgery)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_cosmagicSurgeryText);
        SpellType = SpellType.Unit;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Secret;
        AllowMultipleTargets = false;
        UnitDispelResistance = 10;
        TargetRange = UnlimitedRange;
        SpellControlTypes = SpellControlTypes.Global;
    }

    // UnitSpells.pas:968
    public override SpellCombatInfo GetCombatInfo(Troop? source) => base.GetCombatInfo(source) with { TargetTypes = CombatTargetTypes.Enemy };

    // UnitSpells.pas:940
    public override bool ValidTargetUnit(Troop source, Troop target)
    {
        bool result = base.ValidTargetUnit(source, target);
        return result && target.UnitType.IsBeing;
    }

    // UnitSpells.pas:946
    public override bool CastSpell(Troop source, UnitUserList targets)
    {
        if (targets.Count == 1)
        {
            CosmagicSurgerySpellCaster caster = new(null)
            {
                Holder = CreationHolder(),
                CasterUnit = source,
                CasterSpellId = SpellId,
                Target = targets.ItemOrNull(0),
                FaceIndex = targets.ItemOrNull(0) is Hero faceTarget ? faceTarget.FaceIndex : 0,
            };

            Engine.LocalInput.ChooseSpellTargets(caster);
            return true;
        }
        else
        {
            return false;
        }
    }

    // UnitSpells.pas:915
    public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data)
    {
        if (ValidTargetUnit(source, target))
        {
            bool hasAbility = target.GetAbilityEnabled(AbilityId.CosmagicSurgery) || target.ExpandAbility(AbilityId.CosmagicSurgery);

            if (hasAbility)
            {
                // Ability 126 stores the enchantment its ability builds. Another enchantment fails.
                // Null stays null and the upkeep write fails on it.
                CosmagicSurgeryEnchantment enchantment = (CosmagicSurgeryEnchantment)target.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.CosmagicSurgery).Enchantment;
                enchantment.SetUpkeep(ManaUpkeep);
                enchantment.FaceIndex = data[0];
                enchantment.SetSource(source.Player);
            }

            // { Original succeeds even when expansion fails. }
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_cosmagicSurgeryText = "Cosmagic Surgery";
}

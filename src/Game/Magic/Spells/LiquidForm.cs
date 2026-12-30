// Translated from UnitSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class LiquidForm : UnitSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override bool ScaleCombatDamage => false;

    // UnitSpells.pas:741
    public LiquidForm(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.LiquidForm)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.LiquidFormText);
        BaseManaCost = 5;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Water;
        AIValue = 300;
        TargetRange = 12;
        UnitDispelResistance = 5;
        SpellControlTypes = SpellControlTypes.Global | SpellControlTypes.Combat;
    }

    // UnitSpells.pas:783
    public override void PlayDefaultCastEffects(PlayerId? player, int x, int y, int mapLevel)
    {
        base.PlayDefaultCastEffects(player, x, y, mapLevel);
        StrategicMap strategicMap = Engine.StrategicMap;
        if (player == strategicMap.SeatedPlayer || strategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0))
        {
            _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(1);
        }
    }

    // UnitSpells.pas:774
    public override bool ValidTargetUnit(Troop source, Troop target)
    {
        bool result = base.ValidTargetUnit(source, target);
        result = result && !target.GetAbilityEnabled(AbilityId.LiquidForm);
        return result && ((!target.GetAbilityEnabled(AbilityId.PhysicalImmunity) && !target.GetAbilityEnabled(AbilityId.PhysicalProtection)) || (!target.GetAbilityEnabled(AbilityId.Swimming) && !target.GetAbilityEnabled(AbilityId.Flying) && !target.GetAbilityEnabled(AbilityId.Floating)));
    }

    // UnitSpells.pas:755
    public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data)
    {
        if (ValidTargetUnit(source, target))
        {
            if (target.ExpandAbility(AbilityId.LiquidForm))
            {
                UnitEnchantment enchantment = target.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.LiquidForm).Enchantment;
                enchantment.SetUpkeep(ManaUpkeep);
                enchantment.SetSource(source.Player);
                enchantment.DispelResistance = UnitDispelResistance.TruncateToSByte();
            }

            // { Original succeeds even when expansion fails. }
            return true;
        }
        else
        {
            return false;
        }
    }
}

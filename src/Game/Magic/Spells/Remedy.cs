// Translated from UnitSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

public class Remedy : UnitSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Mend;

    // UnitSpells.pas:458. The hits this spell restores.
    private const int RestoredHits = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;

    // UnitSpells.pas:424
    public Remedy(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Remedy)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_remedyText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Cosmos;
        TargetRange = 12;
        SpellControlTypes = SpellControlTypes.Global | SpellControlTypes.Combat;
    }

    // UnitSpells.pas:458
    public override bool ValidTargetUnit(Troop source, Troop target)
    {
        bool result = base.ValidTargetUnit(source, target);
        return result && (target.GetHitPoints() != target.Hits || target.GetAbilityEnabled(AbilityId.Poisoned) || target.GetAbilityEnabled(AbilityId.Stunned) || target.GetAbilityEnabled(AbilityId.Panicked) || target.GetAbilityEnabled(AbilityId.HolyFear) || target.GetAbilityEnabled(AbilityId.Cursed) || target.GetAbilityEnabled(AbilityId.Burning));
    }

    // UnitSpells.pas:436
    public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data)
    {
        if (ValidTargetUnit(source, target))
        {
            int hitPoints = target.GetHitPoints() + RestoredHits;
            if (hitPoints > target.Hits)
            {
                hitPoints = target.Hits;
            }

            target.SetHitPoints((sbyte)hitPoints);
            _ = target.RemoveAbility(AbilityId.Cursed);
            _ = target.RemoveAbility(AbilityId.Poisoned);
            _ = target.RemoveAbility(AbilityId.Panicked);
            _ = target.RemoveAbility(AbilityId.HolyFear);
            _ = target.RemoveAbility(AbilityId.Stunned);
            _ = target.RemoveAbility(AbilityId.Burning);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_remedyText = "Remedy";
}

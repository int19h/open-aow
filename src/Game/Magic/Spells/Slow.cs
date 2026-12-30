// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Slow : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override bool ScaleCombatDamage => false;

    // CombatSpells.pas:1284
    public Slow(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Slow)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.SlowText);
        CombatInfo = CombatInfo with
        {
            Attack = 9,
            Damage = 0,
            DamageTypes = DamageTypes.NonSpecific,
            RepeatCount = 1,
            Range = 12
        };
    }

    // CombatSpells.pas:1313
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        SlowCombatAction action = new(null) { Holder = CreationHolder(), SourceId = source.Id, TargetId = target.Id, SpellId = SpellId };
        if (chargeMana)
        {
            action.ManaCost = CastingManaWithOriginalSlip;
        }

        if (!target.GetAbilityEnabled(AbilityId.Slow))
        {
            int resistance = target.GetResistance();
            action.Succeeded = HitChance.HitRole(CombatInfo.Attack - resistance, engine: Engine);
        }

        return action;
    }

    // CombatSpells.pas:1300
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target) => default;
}

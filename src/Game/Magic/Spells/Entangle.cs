// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Entangle : CombatSpell
{
    // CombatSpells.pas:1352
    public Entangle(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Entangle)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), S: GameText.EntangleText);
        CombatInfo = CombatInfo with
        {
            Attack = 7,
            Damage = 0,
            DamageTypes = DamageTypes.NonSpecific,
            RepeatCount = 1,
            Range = 12
        };
    }

    // CombatSpells.pas:1368
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        EntangleSpellCombatAction action = new(null);
        return RefCountedInitialization.Run(action, initialize: () =>
        {
            action.Holder = CreationHolder();
            action.SourceId = source.Id;
            action.TargetId = target.Id;
            action.SpellId = SpellId;
            if (chargeMana)
            {
                action.ManaCost = GetCastingManaWithOriginalSlip();
            }

            if (!target.GetAbilityEnabled(AbilityId.Flying) && !target.GetAbilityEnabled(AbilityId.Entangled))
            {
                int resistance = target.GetResistance();
                action.Succeeded = HitChance.HitRole(CombatInfo.Attack - resistance, engine: GetEngine());
            }
        });
    }

    // CombatSpells.pas:1383
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target)
    {
        if (!target.GetAbilityEnabled(AbilityId.Flying) && !target.GetAbilityEnabled(AbilityId.Entangled))
        {
            int resistance = target.GetResistance();
            float hitRoleProbability = HitChance.HitRoleProbability(CombatInfo.Attack - resistance);
            int hitPoints = target.HitPoints;
            return new AbilityDamageValues(
                SourceDamage: Round((double)(hitPoints * 100) * hitRoleProbability),
                SourceCost: target.HitPoints,
                TargetDamage: 0,
                TargetCost: 0,
                DamageTypes: DamageTypes.NonSpecific);
        }
        else
        {
            return default;
        }
    }
}

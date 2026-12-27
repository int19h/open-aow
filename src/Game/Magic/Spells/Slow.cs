// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Slow : CombatSpell
{
    // CombatSpells.pas:1284
    public Slow(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Slow)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), S: GameText.SlowText);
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
        SlowCombatAction action = new(null);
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

            if (!target.GetAbilityEnabled(AbilityId.Slow))
            {
                int resistance = target.GetResistance();
                action.Succeeded = HitChance.HitRole(CombatInfo.Attack - resistance, engine: GetEngine());
            }
        });
    }

    // CombatSpells.pas:1300
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target) => default;
}

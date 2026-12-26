// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class AnimateDead : CombatSpell
{
    // CombatSpells.pas:2046
    public AnimateDead(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.AnimateDead)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), S: s_animateDeadText);
        CombatInfo = CombatInfo with
        {
            Attack = 0,
            Damage = 0,
            DamageTypes = DamageTypes.None,
            RepeatCount = 1,
            Range = SpellCombatInfo.UnlimitedRange
        };
    }

    // CombatSpells.pas:2079
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        AnimateDeadCombatAction action = new(null);
        return RefCountedInitialization.Run(action, initialize: () =>
        {
            action.Holder = CreationHolder();
            action.SourceId = source.Id;
            action.TargetId = target.Id;
            action.Succeeded = target.Status.Contains(CombatObjectStatuses.Destroyed);
            action.SpellId = SpellId;
            if (chargeMana)
            {
                action.ManaCost = GetCastingManaWithOriginalSlip();
            }
        });
    }

    // CombatSpells.pas:2061
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject source, CombatObject target, WallSituation wallSituation, AbilityDamageValues values)
    {
        if (target.Status.Contains(CombatObjectStatuses.Destroyed))
        {
            // { Original leaves the other damage-value fields unchanged on success. }
            return values with
            {
                SourceDamage = 200,
                DamageTypes = DamageTypes.None
            };
        }
        else
        {
            return default;
        }
    }

    private static readonly string s_animateDeadText = "Animate Dead";
}

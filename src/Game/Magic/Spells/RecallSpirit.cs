// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class RecallSpirit : CombatSpell
{
    // CombatSpells.pas:1975
    public RecallSpirit(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.RecallSpirits)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), S: s_recallSpiritText);
        CombatInfo = CombatInfo with
        {
            Attack = 0,
            Damage = 0,
            DamageTypes = DamageTypes.None,
            RepeatCount = 1,
            Range = SpellCombatInfo.UnlimitedRange
        };
    }

    // CombatSpells.pas:2008
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        RecallSpiritCombatAction action = new(null);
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

    // CombatSpells.pas:1990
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

    private static readonly string s_recallSpiritText = "Recall Spirits";
}

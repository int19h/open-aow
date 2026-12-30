// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class RecallSpirit : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Resurrect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override RangedEventKind RangedEventKind => RangedEventKind.Resurrection;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1975
    public RecallSpirit(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.RecallSpirits)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_recallSpiritText);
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
        RecallSpiritCombatAction action = new(null)
        {
            Holder = CreationHolder(),
            SourceId = source.Id,
            TargetId = target.Id,
            Succeeded = target.Status.Contains(CombatObjectStatuses.Destroyed),
            SpellId = SpellId,
        };
        if (chargeMana)
        {
            action.ManaCost = CastingManaWithOriginalSlip;
        }

        return action;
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

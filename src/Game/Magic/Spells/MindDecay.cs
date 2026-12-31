// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Rtl.Host;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class MindDecay : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.MindDecay;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override bool ScaleCombatDamage => false;
    public override bool ScaleCombatHexDamage => false;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.BestEnemyArea;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Caster;
    public override BattleParticleStyle BattleParticleStyle => BattleParticleStyle.Decay;

    // CombatSpells.pas:1190
    public MindDecay(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.MindDecay)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_mindDecayText);
        CombatInfo = CombatInfo with
        {
            Attack = 5,
            Damage = 0,
            DamageTypes = DamageTypes.NonSpecific,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    // CombatSpells.pas:1207
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        MindDecayCombatAction action = new(null) { Holder = CreationHolder(), SourceId = source.Id, TargetId = target.Id, SpellId = SpellId };
        if (chargeMana)
        {
            action.ManaCost = CastingManaWithOriginalSlip;
        }

        // A possessed body has no will of its own, so the spell finds nothing to consume (deviations.md section 233).
        bool isPossessed = !GateSwitches.EmulateOriginalBugs && target.GetAbilityEnabled(AbilityId.Possessed);
        if (!isPossessed && target is CombatUnit targetUnit && targetUnit.Troop.UnitType != UnitType.Machine && targetUnit.Troop.GetRace() != RaceNumber.Undead && !targetUnit.Troop.GetAbilityEnabled(AbilityId.Animated) && targetUnit.Troop is not Leader)
        {
            int resistance = target.GetResistance();
            action.Succeeded = HitChance.HitRole(CombatInfo.Attack - resistance, engine: Engine);
        }

        return action;
    }

    private static readonly string s_mindDecayText = "Mind Decay";
}

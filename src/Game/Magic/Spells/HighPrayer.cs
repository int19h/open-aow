// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class HighPrayer : CombatSpell
{
    // CombatSpells.pas:1094. The healing each ally receives from this spell.
    private const int HealingPerAlly = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.HighPrayer;
    public override bool ScaleCombatDamage => false;
    public override bool ReverseAllTargetDamage => true;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.AllUnits;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Caster;

    // CombatSpells.pas:996
    public HighPrayer(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.HighPrayer)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_highPrayerText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 0,
            DamageTypes = DamageTypes.None,
            RepeatCount = 1,
            Range = SpellCombatInfo.UnlimitedRange,
            TargetTypes = CombatTargetTypes.Friend
        };
    }

    // CombatSpells.pas:1013
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        TacticalBattleHighPrayerCombatAction action = new(null)
        {
            Holder = CreationHolder(),
            Succeeded = true,
            SourceId = source.Id,
            TargetId = target.Id,
            SpellId = SpellId,
        };
        if (chargeMana)
        {
            action.ManaCost = CastingManaWithOriginalSlip;
        }

        return action;
    }

    // CombatSpells.pas:1104
    public override AbilityDamageValues TacticalBattleGetDamageValues(CombatObject source, CombatObject target)
    {
        int healing = target.Hits - target.HitPoints;
        if (healing > HealingPerAlly)
        {
            healing = HealingPerAlly;
        }

        int healingValue = healing * 100;
        return healingValue != 0 ? new AbilityDamageValues(SourceDamage: healingValue, SourceCost: healingValue / 100, TargetDamage: 0, TargetCost: 0, DamageTypes: DamageTypes.Death) : default;
    }

    // CombatSpells.pas:1026
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        int healingValue = 0;
        CombatSideIndex side = commands.Source.Side;
        CombatSide combatSide = commands.Combat.Sides[(int)side];
        for (int i = combatSide.Count - 1; i >= 0; i--)
        {
            CombatObject target = combatSide[i];
            if (target.CombatValue != 0 && target is CombatUnit)
            {
                healingValue += AbilityRules.DamageValueToDamageEvaluation((target.Hits - target.HitPoints) * 100, targetDamageValue: 0, commands.Source, target);
            }
        }

        if (healingValue != 0)
        {
            FastBattleSpellCommand command = new(AbilityId.SpellCasting, creator: this)
            {
                Target = null,
                MoveCost = 1,
                SpellId = SpellId,
                ExpectedDamageValue = healingValue
            };
            commands.Add(command);
        }
    }

    // CombatSpells.pas:1054
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        FastBattleHighPrayerCombatAction action = new(null) { Holder = CreationHolder() };
        action.Generate(source);
        if (source is CombatUnit sourceUnit)
        {
            action.ManaCost = sourceUnit.Troop.CastingMana(this);
        }

        source.Combat.ExecuteCombatAction(action);
        return true;
    }

    // CombatSpells.pas:1067
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject source, CombatObject target, WallSituation wallSituation, AbilityDamageValues values)
    {
        CombatSideIndex side = source.Side;
        CombatSide combatSide = source.Combat.Sides[(int)side];
        int healingValue = combatSide.Sum(static ally => ally.CombatValue != 0 && ally is CombatUnit ? Math.Min(ally.Hits - ally.HitPoints, val2: HealingPerAlly) * 100 : 0);

        return healingValue != 0 ? new AbilityDamageValues(SourceDamage: healingValue, SourceCost: healingValue / 100, TargetDamage: 0, TargetCost: 0, DamageTypes: DamageTypes.Death) : default;
    }

    private static readonly string s_highPrayerText = "High Prayer";
}

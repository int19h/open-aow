// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Terror : CombatSpell
{
    // CombatSpells.pas:1854. The attack of the fear roll, before resistance.
    private const int TerrorAttack = 6;

    public override BattleEffectType BattleEffect => BattleEffectType.ScreenNESW;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.AllEnemies;
    public override RangedEventKind RangedEventKind => RangedEventKind.Terror;

    // CombatSpells.pas:1759
    public Terror(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Terror)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_terrorText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 0,
            DamageTypes = DamageTypes.Death,
            RepeatCount = 1,
            Range = SpellCombatInfo.UnlimitedRange
        };
    }

    // CombatSpells.pas:1775
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        TacticalBattleTerrorCombatAction action = new(null) { Holder = CreationHolder() };
        action.Generate(source, target);
        if (chargeMana && source is CombatUnit sourceUnit)
        {
            action.ManaCost = sourceUnit.Troop.CastingMana(this);
        }

        return action;
    }

    // CombatSpells.pas:1862
    public override AbilityDamageValues TacticalBattleGetDamageValues(CombatObject source, CombatObject target)
    {
        int terrorValue = !target.GetAbilityEnabled(AbilityId.Panicked) && target.CombatValue != 0 && target is CombatUnit && !target.ImmunityTypes.Contains(DamageTypes.Death)
            ? Round((double)HitChance.HitRoleProbability(TerrorAttack - target.GetResistance()) * 100)
            : 0;
        return terrorValue != 0 ? new AbilityDamageValues(SourceDamage: terrorValue, SourceCost: terrorValue / 100, TargetDamage: 0, TargetCost: 0, DamageTypes: DamageTypes.Death) : default;
    }

    // CombatSpells.pas:1786
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        int terrorValue = 0;
        CombatSideIndex opponentSide = commands.Source.OpponentSide;
        CombatSide side = commands.Combat.Sides[(int)opponentSide];
        for (int i = side.Count - 1; i >= 0; i--)
        {
            CombatObject target = side[i];
            if (!target.GetAbilityEnabled(AbilityId.Panicked) && target.CombatValue != 0 && target is CombatUnit && !target.ImmunityTypes.Contains(DamageTypes.Death))
            {
                terrorValue += target.GetTargetPriority();
            }
        }

        if (terrorValue != 0)
        {
            FastBattleSpellCommand command = new(AbilityId.SpellCasting, creator: this)
            {
                Target = null,
                MoveCost = 1,
                SpellId = SpellId,
                ExpectedDamageValue = terrorValue
            };
            commands.Add(command);
        }
    }

    // CombatSpells.pas:1815
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        FastBattleTerrorCombatAction action = new(null) { Holder = CreationHolder() };
        action.Generate(source);
        if (source is CombatUnit sourceUnit)
        {
            action.ManaCost = sourceUnit.Troop.CastingMana(this);
        }

        source.Combat.ExecuteCombatAction(action);
        return true;
    }

    // CombatSpells.pas:1828
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject source, CombatObject target, WallSituation wallSituation, AbilityDamageValues values)
    {
        CombatSideIndex opponentSide = source.OpponentSide;
        CombatSide side = source.Combat.Sides[(int)opponentSide];
        int terrorValue = side.Sum(static opponent => !opponent.GetAbilityEnabled(AbilityId.Panicked) && opponent.CombatValue != 0 && opponent is CombatUnit && !opponent.ImmunityTypes.Contains(DamageTypes.Death) ? Round((double)HitChance.HitRoleProbability(TerrorAttack - opponent.GetResistance()) * 100) : 0);

        return terrorValue != 0 ? new AbilityDamageValues(SourceDamage: terrorValue, SourceCost: terrorValue / 100, TargetDamage: 0, TargetCost: 0, DamageTypes: DamageTypes.Death) : default;
    }

    private static readonly string s_terrorText = "Terror";
}

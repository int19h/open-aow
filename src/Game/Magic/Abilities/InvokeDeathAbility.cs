// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Session;
using Aow.Game.Units;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class InvokeDeathAbility : TouchAbility
{
    // AoWAb.PAS:3642. The touch attack, also the first factor of the offensive strength.
    private const int InvokeDeathTouchAttack = 6;

    // AoWAb.PAS:3648. The attack is multiplied by this factor in the offensive strength.
    private const int InvokeDeathStrengthFactor = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;

    // AoWAb.PAS:3437
    public InvokeDeathAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.InvokeDeath)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_invokeDeathText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem;
    }

    // AoWAb.PAS:3532
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        InvokeDeathCombatAction action = CreateCombatAction(source, target);
        source.Combat.ExecuteCombatAction(action);
        if (target.IsEnabled)
        {
            StrikeCombatAction? strike = CombatObject.CreateStrikeCombatAction(target, target: source, defensive: true);
            if (strike is not null)
            {
                source.Combat.ExecuteCombatAction(strike);
            }
        }

        return true;
    }

    // AoWAb.PAS:3464
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if ((!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            return Round((double)((double)defender.GetHitPoints() * probability) * 100);
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:3476
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            int hitPoints = defender.GetHitPoints();
            int unitStrikeDamageValue = Troop.UnitStrikeDamageValue(defender, target: attacker);
            return new AbilityDamageValues(
                SourceCost: hitPoints,
                SourceDamage: Round((double)((double)hitPoints * probability) * 100),
                TargetDamage: Round(unitStrikeDamageValue * ((double)1 - probability)),
                TargetCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: attacker.ProtectionTypes, damageTypes: Engine.GamePack.AbilityControl.GetAbility<StrikeAbility>(AbilityId.Strike).GetDamageTypes(defender), immunityTypes: attacker.ImmunityTypes, damage: defender.GetDamage()),
                DamageTypes: DamageTypes.Death);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3456
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => owner is Troop troop ? new OffensiveStrength(Round(troop.GetAttack() * InvokeDeathTouchAttack * InvokeDeathStrengthFactor * AbilityRules.OffensiveStrengthScale), DamageTypes: DamageTypes.Death) : strength;

    // AoWAb.PAS:3502
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender) && attacker is CombatUnit attackerUnit)
        {
            float probability = CombatTouchRoleProbability(attackerUnit, target: defender);
            int hitPoints = defender.HitPoints;
            int strikeDamageValue = CombatObject.StrikeDamageValue(defender, target: attacker);
            return new AbilityDamageValues(
                SourceCost: hitPoints,
                SourceDamage: Round((double)((double)hitPoints * probability) * 100),
                TargetDamage: Round(strikeDamageValue * ((double)1 - probability)),
                TargetCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: attacker.ProtectionTypes, immunityTypes: attacker.ImmunityTypes, damageTypes: CombatObject.MeleeDamageTypes(defender), damage: defender.GetDamage()),
                DamageTypes: DamageTypes.Death);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3444
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
        => new(TargetTypes: CombatTargetTypes.Enemy, Attack: (sbyte)GetTouchAttack(1), Damage: AbilityCombatInfo.None, DamageTypes: DamageTypes.Death, RepeatCount: 1);

    // AoWAb.PAS:3452
    public override int GetTouchAttack(int level) => InvokeDeathTouchAttack;

    // AoWAb.PAS:3561
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        bool result = base.CanTouch(source, target);
        return result
            ? target is CombatUnit targetUnit && targetUnit.Troop.UnitType is UnitType.Humanoid or UnitType.Creature && targetUnit.Troop.GetRace() != RaceNumber.Undead && !targetUnit.Troop.GetAbilityEnabled(AbilityId.Animated)
            : result;
    }

    // AoWAb.PAS:3554
    public override bool CanTouchUnit(Troop source, Troop target)
    {
        bool result = base.CanTouchUnit(source, target);
        if (result)
        {
            UnitType unitType = target.UnitType;
            return unitType is UnitType.Humanoid or UnitType.Creature && target.GetRace() != RaceNumber.Undead && !target.GetAbilityEnabled(AbilityId.Animated);
        }

        return result;
    }

    // AoWAb.PAS:3527. Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateCombatAction(source, target: target);
    }

    public InvokeDeathCombatAction CreateCombatAction(CombatObject source, CombatObject target)
    {
        InvokeDeathCombatAction result = new(null) { Holder = CreationHolder() };
        result.Initialize(successful: source is CombatUnit sourceUnit && CombatTouchRole(sourceUnit, target), sourceId: source.Id, targetId: target.Id);

        return result;
    }

    private static readonly string s_invokeDeathText = "Invoke Death";
}

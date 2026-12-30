// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class RoundAttackAbility : TouchAbility
{
    // AoWAb.PAS:2485. Offensive strength counts this many strikes. The splash cap is a separate limit.
    private const int RoundAttackStrengthFactor = 3;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.RoundAttackArea;
    public override TouchMoveKind TouchMoveKind => TouchMoveKind.RoundAttack;
    public override bool AllowsEmptyTouchTarget => true;

    // AoWAb.PAS:2262
    public RoundAttackAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.RoundAttack)
    {
        AbilityType = AbilityType.Combat;
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_roundAttackText);
    }

    // AoWAb.PAS:2404
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        Battle combat = source.Combat;
        List<CombatObject> targets = [];
        DamageTypes damageTypes = CombatObject.MeleeDamageTypes(source);
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        if (source is FastBattleUnit fastUnit)
        {
            fastUnit.RoundDistance = 0;
            if (source.FastBattleBehindWall() && source.FastBattleWallInBetween(target.Position) && !target.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing))
            {
                MoveWallCombatAction moveAction = new(null) { Holder = CreationHolder(), CombatObjectId = source.Id, InsideWall = 0 };
                source.Combat.ExecuteCombatAction(moveAction);
            }
        }

        StrikeCombatAction? action = CombatObject.CreateStrikeCombatAction(source, target, defensive: false);
        if (action is not null)
        {
            combat.ExecuteCombatAction(action);
        }

        CombatObject? other;
        for (int i = combat.Sides[(int)target.Side].Count - 1; i >= 0; i--)
        {
            CombatSideIndex side = target.Side;
            other = combat.Sides[(int)side][i];
            if (other != target && other.IsEnabled && other.Position >>> 4 == target.Position >>> 4 && (!other.GetAbilityEnabled(AbilityId.Flying) || source.GetAbilityEnabled(AbilityId.Flying)) && !source.FastBattleWallInBetween(other.Position) && other.FastBattleRoundDistance() <= combat.Round - 1 && (damageTypes & ~other.ImmunityTypes) != DamageTypes.None)
            {
                targets.Add(other);
            }
        }

        int count = Engine.StrategicMap.Random(2) + 1;
        while (count != 0 && targets.Count != 0)
        {
            // The index is below the count, and the list holds only targets.
            other = targets[Engine.StrategicMap.Random(targets.Count)]!;
            action = CombatObject.CreateStrikeCombatAction(source, target: other, defensive: false);
            if (action is not null)
            {
                combat.ExecuteCombatAction(action);
            }

            _ = targets.Remove(other);
            count -= 1;
        }
        return true;
    }

    // AoWAb.PAS:2286
    public override int GetDamageValue(Troop attacker, Troop defender) => CanTouchUnit(attacker, target: defender) ? Troop.UnitStrikeDamageValue(attacker, target: defender) * 2 : 0;

    // AoWAb.PAS:2318
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouchUnit(attacker, target: defender))
        {
            int unitStrikeDamageValue = Troop.UnitStrikeDamageValue(attacker, target: defender);
            DamageTypes damageTypes = Engine.GamePack.AbilityControl.GetAbility<StrikeAbility>(AbilityId.Strike).GetDamageTypes(attacker);
            DamageTypes immunityTypes = defender.ImmunityTypes;
            return new AbilityDamageValues(
                SourceDamage: unitStrikeDamageValue * 2,
                SourceCost: 0,
                TargetDamage: Troop.UnitStrikeDamageValue(attacker, target: defender),
                TargetCost: 0,
                DamageTypes: damageTypes & ~immunityTypes);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2270
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        if (owner is Troop troop)
        {
            int attack = troop.GetAttack();
            int damage = troop.GetDamage();

            return new OffensiveStrength(
                AbilityRules.LimitedDamage(attack, defense: damage, damage: 1) * RoundAttackStrengthFactor,
                DamageTypes: Engine.GamePack.AbilityControl.GetAbility<StrikeAbility>(AbilityId.Strike).GetDamageTypes(owner));
        }

        return strength;
    }

    // AoWAb.PAS:2338
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender))
        {
            DamageTypes damageTypes = CombatObject.MeleeDamageTypes(attacker);
            damageValues = new AbilityDamageValues(
                SourceDamage: CombatObject.StrikeDamageValue(attacker, target: defender),
                SourceCost: attacker.GetDamage(),
                TargetDamage: CombatObject.StrikeDamageValue(defender, target: attacker),
                TargetCost: defender.GetDamage(),
                DamageTypes: damageTypes & ~defender.ImmunityTypes);
            Battle combat = attacker.Combat;
            int count = 0;
            for (int i = combat.Sides[(int)defender.Side].Count - 1; i >= 0; i--)
            {
                // { Preserve the original saved registers. }
                CombatSideIndex side = defender.Side;
                CombatObject? target = combat.Sides[(int)side][i];
                // { Original tests Defender's flying ability here, rather than Target's. }
                if (target != defender && target.IsEnabled && target.Position >>> 4 == defender.Position >>> 4 && (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)) && !attacker.FastBattleWallInBetween(target.Position) && target.FastBattleRoundDistance() <= combat.RoundDistance && (damageTypes & ~target.ImmunityTypes) != DamageTypes.None)
                {
                    count += 1;
                }
            }

            if (count != 0)
            {
                if (count > AbilityRules.SplashTargetLimit)
                {
                    count = AbilityRules.SplashTargetLimit;
                }

                return damageValues with { SourceDamage = damageValues.SourceDamage + Round((double)(damageValues.SourceDamage * count) / AbilityRules.SplashTargetLimit) };
            }

            return damageValues;
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2383
    public override AbilityDamageValues TacticalBattleGetDamageValues(CombatObject attacker, CombatObject defender, AbilityDamageValues damageValues)
    {
        if (CanTouch(attacker, target: defender))
        {
            // { Original repeats the forward strike instead of reversing the arguments. }
            return new AbilityDamageValues(
                SourceDamage: CombatObject.StrikeDamageValue(attacker, target: defender) * 2,
                SourceCost: attacker.GetDamage() * 2,
                TargetDamage: CombatObject.StrikeDamageValue(attacker, target: defender),
                TargetCost: defender.GetDamage(),
                DamageTypes: CombatObject.MeleeDamageTypes(attacker) & ~defender.ImmunityTypes);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2294
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
    {
        return owner is Troop source
            ? new AbilityCombatInfo(
                TargetTypes: CombatTargetTypes.Enemy,
                Attack: (sbyte)source.GetAttack(),
                Damage: (sbyte)source.GetDamage(),
                DamageTypes: Engine.GamePack.AbilityControl.GetAbility<StrikeAbility>(AbilityId.Strike).GetDamageTypes(source),
                RepeatCount: 2)
            : new AbilityCombatInfo(
                TargetTypes: CombatTargetTypes.Enemy,
                Attack: AbilityCombatInfo.None,
                Damage: AbilityCombatInfo.None,
                DamageTypes: DamageTypes.Physical,
                RepeatCount: 2);
    }

    private static readonly string s_roundAttackText = "Round Attack";
}

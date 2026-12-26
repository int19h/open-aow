// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Rtl;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class BreathAbility : RangedAttackAbility
{
    // AoWAb.PAS:4852
    public BreathAbility(CustomNode? owner, EngineObject holder, AbilityId abilityId) : base(owner, holder: holder, abilityId: abilityId)
    {
        RangeRangedAttack = CombatRange.Short;
        AttackRepeatRangedAttack = 1;
        AttackRangedAttack = 7;
        DamageRangedAttack = 5;
    }

    public override StrikeTargets StrikeReach => AbilityId == AbilityId.FireBreath
        ? StrikeTargets.Units | StrikeTargets.Structures | StrikeTargets.Terrain
        : StrikeTargets.Units;

    // AoWAb.PAS:4894
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        bool result = base.FastBattleExecuteCombatCommand(source, command);
        if (result)
        {
            Battle combat = source.Combat;
            DelphiList<CombatObject> targets = [];
            // The prefetch that made the command set its target.
            CombatObject target = command.Target!;
            CombatObject? other;
            for (int i = combat.Sides[(int)target.Side].GetCount() - 1; i >= 0; i--)
            {
                CombatSideIndex side = target.Side;
                other = combat.Sides[(int)side].GetObjects(i);
                bool isAffected = other != target && other.GetEnabled() && other.Position >>> 4 == target.Position >>> 4 && other.FastBattleRoundDistance() <= combat.RoundDistance;
                if (isAffected)
                {
                    DamageTypes immunityTypes = other.GetImmunityTypes();
                    isAffected = (DamageTypesRangedAttack & ~immunityTypes) != DamageTypes.None;
                }

                if (isAffected)
                {
                    _ = targets.Add(other);
                }
            }

            int count = GetEngine().StrategicMap.Random(2) + 1;
            while (count != 0 && targets.Count != 0)
            {
                // The loop above adds objects only.
                other = targets[GetEngine().StrategicMap.Random(targets.Count)];
                RangedAttackCombatAction action = CreateRangedAttackCombatAction(source, target: other!, attackPenalty: 2);
                RefCountedInitialization.HandOffAndRelease(action, handOff: () => source.Combat.ExecuteCombatAction(action));
                _ = targets.Remove(other);
                count -= 1;
            }
        }

        return result;
    }

    // AoWAb.PAS:4860
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        int attackRepeatRangedAttack = GetAttackRepeatRangedAttack(owner);
        int damageRangedAttack = GetDamageRangedAttack(owner);
        int damage = AbilityRules.LimitedDamage(GetAttackRangedAttack(owner), defense: damageRangedAttack, damage: attackRepeatRangedAttack);
        return new OffensiveStrength(damage * 2, DamageTypes: GetDamageTypesRangedAttack(owner));
    }

    // AoWAb.PAS:4866
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        damageValues = base.FastBattleGetDamageValues(attacker, defender, wallSituation, damageValues);
        if (damageValues.SourceDamage != 0)
        {
            Battle combat = attacker.Combat;
            int count = 0;
            for (int i = combat.Sides[(int)defender.Side].GetCount() - 1; i >= 0; i--)
            {
                CombatSideIndex side = defender.Side;
                CombatObject target = combat.Sides[(int)side].GetObjects(i);
                bool isAffected = target != defender && target.GetEnabled() && target.Position >>> 4 == defender.Position >>> 4 && target.FastBattleRoundDistance() <= combat.RoundDistance;
                if (isAffected)
                {
                    DamageTypes immunityTypes = target.GetImmunityTypes();
                    isAffected = (DamageTypesRangedAttack & ~immunityTypes) != DamageTypes.None;
                }

                if (isAffected)
                {
                    count += 1;
                }
            }

            if (count != 0)
            {
                if (count > 3)
                {
                    count = 3;
                }

                return damageValues with { SourceDamage = damageValues.SourceDamage + Round((double)(damageValues.SourceDamage * count) / 3) };
            }
        }

        return damageValues;
    }

    // AoWAb.PAS:4930
    public override AbilityDamageValues TacticalBattleGetDamageValues(CombatObject attacker, CombatObject defender, AbilityDamageValues damageValues) => base.FastBattleGetDamageValues(attacker, defender, wallSituation: WallSituation.None, damageValues);
}

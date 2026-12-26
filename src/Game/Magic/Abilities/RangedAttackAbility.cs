// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Rtl;

namespace Aow.Game.Magic.Abilities;

// (range, damage, attack, packed damage types, repeats)
public class RangedAttackAbility : AdjustableAbility
{
    // AoWAb.PAS:4653
    public RangedAttackAbility(CustomNode? owner, EngineObject holder, AbilityId abilityId) : base(owner, holder: holder, abilityId: abilityId)
    {
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem;
        AbilityType = AbilityType.Combat;
    }

    public CombatRange RangeRangedAttack { get; init; }
    public int DamageRangedAttack { get; init; }
    public int AttackRangedAttack { get; init; }

    public DamageTypes DamageTypesRangedAttack { get; init; }

    public int AttackRepeatRangedAttack { get; init; }

    public override StrikeTargets StrikeReach
        => AbilityId == AbilityId.HurlBoulder || AbilityId == AbilityId.FireCannon
            ? StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain
            : AbilityId == AbilityId.CallFlames
                ? StrikeTargets.Units | StrikeTargets.WoodenWalls | StrikeTargets.Structures | StrikeTargets.Terrain
                : StrikeTargets.None;

    public override DamageCombatAction CreateStrikeCombatAction(CombatObject attacker, CombatUnit target)
        => CreateRangedAttackCombatAction(attacker, target: target, attackPenalty: 0);

    // AoWAb.PAS:4694
    public override CombatMode GetCombatMode(AbilityOwner? owner) => CombatRangeToCombatMode(GetRangeRangedAttack(owner));

    // AoWAb.PAS:4698
    public override WallCombatFeatures GetWallCombatFeatures(AbilityOwner owner)
    {
        return GetDamageTypesRangedAttack(owner).Contains(DamageTypes.Wall)
            ? WallCombatFeatures.WallBreaching | WallCombatFeatures.Participate
            : WallCombatFeatures.Participate;
    }

    // AoWAb.PAS:4659
    public override AbilityControlTypes GetControlType(AbilityOwner owner) => AbilityControlTypes.CombatAction;

    // AoWAb.PAS:4832
    public override bool FastBattleValidRoundDistance(CombatObject source, CombatObject target)
    {
        int distance = source.Combat.RoundDistance;
        CombatRange range = GetRangeRangedAttack(source.AbilityOwner);
        if (range == CombatRange.Long)
        {
            distance += 4;
        }
        else
        {
            if (range == CombatRange.Medium)
            {
                distance += 2;
            }
            else
            {
                if (range == CombatRange.Short)
                {
                    distance += 1;
                }
            }
        }

        return distance >= target.FastBattleRoundDistance();
    }

    // AoWAb.PAS:4808
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        AbilityDamageValues values = default;
        for (int i = 0, last = commands.TargetSide.GetCount() - 1; i <= last; i++)
        {
            CombatObject target = commands.TargetSide.GetObjects(i);
            if (target.GetEnabled() && FastBattleValidRoundDistance(commands.Source, target))
            {
                values = FastBattleGetDamageValues(wallSituation: commands.Source.Combat.GetWallSituation(commands.Source, target), attacker: commands.Source, defender: target, damageValues: values);
                if (values.SourceDamage != 0)
                {
                    FastBattleCommand command = new(AbilityId)
                    {
                        Target = commands.TargetSide.GetObjects(i),
                        MoveCost = 1,
                        ExpectedDamageValue = AbilityRules.DamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: values.TargetDamage, commands.Source, target)
                    };
                    commands.Add(command);
                }
            }
        }
    }

    // AoWAb.PAS:4787
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        int penalty = source.Combat.GetWallSituation(source, target) == WallSituation.Target ? 2 : 0;

        if (target.GetEnabled())
        {
            for (int i = GetAttackRepeatRangedAttack(source.AbilityOwner) - 1; i >= 0; i--)
            {
                RangedAttackCombatAction action = CreateRangedAttackCombatAction(source, target, attackPenalty: penalty);
                RefCountedInitialization.HandOffAndRelease(action, handOff: () => source.Combat.ExecuteCombatAction(action));
            }

            source.State |= FastBattleUnitStates.Vulnerable;
        }

        return true;
    }

    public override CombatAction CreateRangedCombatAction(CombatUnit source, CombatUnit target)
        => CreateRangedAttackCombatAction(source, target: target, attackPenalty: 0);

    // AoWAb.PAS:4708
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        int hitPoints = defender.GetHitPoints();
        int defense = defender.GetDefense();
        int resistance = defender.GetResistance();
        DamageTypes immunityTypes = defender.GetImmunityTypes();
        DamageTypes protectionTypes = defender.GetProtectionTypes();
        DamageTypes damageTypesRangedAttack = GetDamageTypesRangedAttack(attacker);
        int damageRangedAttack = GetDamageRangedAttack(attacker);
        int result = AbilityRules.StatisticsToLimitedDamageValue(GetAttackRangedAttack(attacker), damage: damageRangedAttack, damageTypes: damageTypesRangedAttack, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes);
        int repeats = GetAttackRepeatRangedAttack(attacker);
        return result * repeats;
    }

    // AoWAb.PAS:4717
    // Original leaves both cost fields untouched.
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        int defense = defender.GetDefense();
        if (wallSituation == WallSituation.Target)
        {
            defense += 2;
        }

        int hitPoints = defender.GetHitPoints();
        int resistance = defender.GetResistance();
        DamageTypes immunityTypes = defender.GetImmunityTypes();
        DamageTypes protectionTypes = defender.GetProtectionTypes();
        DamageTypes damageTypesRangedAttack = GetDamageTypesRangedAttack(attacker);
        int damageRangedAttack = GetDamageRangedAttack(attacker);
        int damage = AbilityRules.StatisticsToLimitedDamageValue(GetAttackRangedAttack(attacker), damage: damageRangedAttack, damageTypes: damageTypesRangedAttack, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes);
        int repeats = GetAttackRepeatRangedAttack(attacker);
        damage *= repeats;
        return damageValues with
        {
            SourceDamage = damage,
            TargetDamage = 0,
            DamageTypes = GetDamageTypesRangedAttack(attacker)
        };
    }

    // AoWAb.PAS:4703
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        int attackRepeatRangedAttack = GetAttackRepeatRangedAttack(owner);
        int damageRangedAttack = GetDamageRangedAttack(owner);
        int damage = AbilityRules.LimitedDamage(GetAttackRangedAttack(owner), defense: damageRangedAttack, damage: attackRepeatRangedAttack);
        return new OffensiveStrength(damage, DamageTypes: GetDamageTypesRangedAttack(owner));
    }

    // AoWAb.PAS:4732
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        CombatRange range = GetRangeRangedAttack(attacker.AbilityOwner);
        if (wallSituation == WallSituation.None || range is CombatRange.Medium or CombatRange.Long || attacker.GetAbilityEnabled(AbilityId.Flying))
        {
            DamageTypes protectionTypes = defender.GetProtectionTypes();
            DamageTypes immunityTypes = defender.GetImmunityTypes();
            DamageTypes damageTypes = GetDamageTypesRangedAttack(attacker.AbilityOwner);
            int damage = GetDamageRangedAttack(attacker.AbilityOwner);
            int defense = defender.GetDefense();
            if (wallSituation == WallSituation.Target)
            {
                defense += 2;
            }

            int hitPoints = defender.HitPoints;
            int resistance = defender.GetResistance();
            int damageValue = AbilityRules.StatisticsToLimitedDamageValue(GetAttackRangedAttack(attacker.AbilityOwner), damage, damageTypes, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes);
            int repeats = GetAttackRepeatRangedAttack(attacker.AbilityOwner);
            // { Original swaps protection and immunity for maximum damage. }
            int maximumDamage = AbilityRules.StatisticsToMaxDamage(damage, damageTypes, immunityTypes: protectionTypes, protectionTypes: immunityTypes);
            return new AbilityDamageValues(
                SourceDamage: damageValue * repeats,
                SourceCost: maximumDamage * repeats,
                TargetDamage: 0,
                TargetCost: 0,
                DamageTypes: damageTypes);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:4769
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
    {
        return new AbilityCombatInfo(
            TargetTypes: CombatTargetTypes.Enemy,
            Attack: (sbyte)GetAttackRangedAttack(owner),
            Damage: (sbyte)GetDamageRangedAttack(owner),
            DamageTypes: GetDamageTypesRangedAttack(owner),
            RepeatCount: (sbyte)GetAttackRepeatRangedAttack(owner));
    }

    // AoWAb.PAS:4661
    public virtual CombatRange GetRangeRangedAttack(AbilityOwner? owner) => RangeRangedAttack;

    // AoWAb.PAS:4665
    public virtual int GetDamageRangedAttack(AbilityOwner? owner)
    {
        int result = DamageRangedAttack;
        if (owner is not null && owner.GetOwnAbilityEnabled(AbilityId.Marksmanship))
        {
            switch (owner.GetOwnAbilityLevel(AbilityId.Marksmanship))
            {
                case 2:
                    return (result + 1).TruncateToSByte();
                case 3:
                    return (result + 1).TruncateToSByte();
                case 4:
                    return (result + 2).TruncateToSByte();
                default:
                    break;
            }
        }

        return result;
    }

    // AoWAb.PAS:4675
    public virtual int GetAttackRangedAttack(AbilityOwner? owner)
    {
        int result = AttackRangedAttack;
        if (owner is not null && owner.GetOwnAbilityEnabled(AbilityId.Marksmanship))
        {
            switch (owner.GetOwnAbilityLevel(AbilityId.Marksmanship))
            {
                case 1:
                    return (result + 1).TruncateToSByte();
                case 2:
                    return (result + 1).TruncateToSByte();
                case 3:
                    return (result + 2).TruncateToSByte();
                case 4:
                    return (result + 2).TruncateToSByte();
                default:
                    break;
            }
        }

        return result;
    }

    // AoWAb.PAS:4686
    public virtual int GetAttackRepeatRangedAttack(AbilityOwner? owner) => AttackRepeatRangedAttack;

    // AoWAb.PAS:4690
    public virtual DamageTypes GetDamageTypesRangedAttack(AbilityOwner? owner) => DamageTypesRangedAttack;

    // AoWAb.PAS:4777
    public RangedAttackCombatAction CreateRangedAttackCombatAction(CombatObject source, CombatObject target, int attackPenalty)
    {
        RangedAttackCombatAction action = new(null);
        return RefCountedInitialization.Run(action, initialize: () =>
        {
            action.Holder = CreationHolder();
            action.Generate(damage: GetDamageRangedAttack(source.AbilityOwner), damageTypes: GetDamageTypesRangedAttack(source.AbilityOwner), source: source, target: target, attack: (GetAttackRangedAttack(source.AbilityOwner) - attackPenalty).TruncateToSByte());
            action.AbilityId = AbilityId;
        });
    }

    private static CombatMode CombatRangeToCombatMode(CombatRange range)
    {
        return range switch
        {
            CombatRange.Long => CombatMode.LongRange,
            CombatRange.Medium => CombatMode.MediumRange,
            CombatRange.Short => CombatMode.ShortRange,
            CombatRange.Touch => CombatMode.Touch,
            _ => CombatMode.None,
        };
    }

    public enum CombatRange : byte
    {
        Touch = 0, Short = 1, Medium = 2, Long = 3
    }
}

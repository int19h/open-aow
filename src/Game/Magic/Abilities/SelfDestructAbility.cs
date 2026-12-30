// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

namespace Aow.Game.Magic.Abilities;

public class SelfDestructAbility : TouchAbility
{
    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool IgnoreOwnDamage => true;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.SelfDestructArea;
    public override bool PlayEffectStartSound => true;
    public override TouchMoveKind TouchMoveKind => TouchMoveKind.SelfDestruct;
    public override bool AllowsEmptyTouchTarget => true;

    // AoWAb.PAS:2136
    public SelfDestructAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.SelfDestruct)
    {
        AbilityType = AbilityType.Combat;
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_selfDestructText);
        SelectionTypes = AbilitySelectionTypes.Unit;
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    public override DamageCombatAction CreateStrikeCombatAction(CombatObject attacker, CombatUnit target)
        => CreateSelfDestructCombatAction(attacker, target: target);

    // AoWAb.PAS:2222
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        SelfDestructCombatAction action = CreateSelfDestructCombatAction(source, target);
        source.Combat.ExecuteCombatAction(action);
        return true;
    }

    // AoWAb.PAS:2145
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if (CanTouchUnit(attacker, target: defender))
        {
            int hitPoints = defender.GetHitPoints();
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.ImmunityTypes;
            DamageTypes protectionTypes = defender.ProtectionTypes;
            return AbilityRules.StatisticsToLimitedDamageValue(8, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes);
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:2154
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouchUnit(attacker, target: defender))
        {
            int hitPoints = defender.GetHitPoints();
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.ImmunityTypes;
            DamageTypes protectionTypes = defender.ProtectionTypes;
            int attackerHitPoints = attacker.GetHitPoints();
            return new AbilityDamageValues(
                DamageTypes: DamageTypes.Fire | DamageTypes.Wall,
                SourceDamage: AbilityRules.StatisticsToLimitedDamageValue(8, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes),
                SourceCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: defender.ProtectionTypes, immunityTypes: defender.ImmunityTypes, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall),
                TargetDamage: attackerHitPoints * 100,
                TargetCost: attacker.GetHitPoints());
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2205
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => new(AbilityRules.LimitedDamage(8, defense: 6, damage: 1), DamageTypes: DamageTypes.Fire | DamageTypes.Wall);

    // AoWAb.PAS:2175
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender))
        {
            int hitPoints = defender.HitPoints;
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.ImmunityTypes;
            DamageTypes protectionTypes = defender.ProtectionTypes;
            int attackerHitPoints = attacker.HitPoints;
            return new AbilityDamageValues(
                DamageTypes: DamageTypes.Fire | DamageTypes.Wall,
                SourceDamage: AbilityRules.StatisticsToLimitedDamageValue(8, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes),
                SourceCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: defender.ProtectionTypes, immunityTypes: defender.ImmunityTypes, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall),
                TargetDamage: attackerHitPoints * 100,
                TargetCost: attacker.HitPoints);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2196
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
        => new(TargetTypes: CombatTargetTypes.Enemy, Attack: 8, Damage: 6, DamageTypes: DamageTypes.Fire | DamageTypes.Wall, RepeatCount: AbilityCombatInfo.None);

    // AoWAb.PAS:2235
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        return source.Side == CombatSideIndex.Defender
            ? !source.FastBattleBehindWall() || !source.FastBattleWallInBetween(target.Position) || target.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing)
            : !target.FastBattleBehindWall() || !source.FastBattleWallInBetween(target.Position) || source.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing);
    }

    // AoWAb.PAS:2257
    public override bool CanTouchUnit(Troop source, Troop target) => true;

    // AoWAb.PAS:2216
    public SelfDestructCombatAction CreateSelfDestructCombatAction(CombatObject source, CombatObject target)
    {
        SelfDestructCombatAction result = new(null) { Holder = CreationHolder() };
        result.Generate(source, target, attack: 8, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall);

        return result;
    }

    private static readonly string s_selfDestructText = "Self Destruct";
}

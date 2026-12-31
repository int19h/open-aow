// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class EntangleAbility : TouchAbility
{
    // AoWAb.PAS:3165. The touch attack, also the first factor of the offensive strength.
    private const int EntangleTouchAttack = 7;

    // AoWAb.PAS:3183. The attack is multiplied by this factor in the offensive strength.
    private const int EntangleStrengthFactor = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool ScaleCombatDamage => false;

    // AoWAb.PAS:2968
    public EntangleAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Entangle)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: GameText.EntangleText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem;
    }

    // The touch only holds the target. It does no damage.
    public override bool FastBattleCanDecide(FastBattleCommand command) => false;

    // AoWAb.PAS:3058
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        EntangleCombatAction action = CreateEntangleCombatAction(source, target);
        source.Combat.ExecuteCombatAction(action);
        if (!action.Successful)
        {
            StrikeCombatAction? strike = CombatObject.CreateStrikeCombatAction(target, target: source, defensive: true);
            if (strike is not null)
            {
                source.Combat.ExecuteCombatAction(strike);
            }
        }

        return true;
    }

    // AoWAb.PAS:2999
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if (CanTouchUnit(attacker, target: defender) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            return Round((double)((double)defender.GetHitPoints() * probability) * 100);
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:3012
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouchUnit(attacker, target: defender) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            int hitPoints = defender.GetHitPoints();
            int unitStrikeDamageValue = Troop.UnitStrikeDamageValue(defender, target: attacker);
            return new AbilityDamageValues(
                SourceDamage: Round((double)((double)hitPoints * probability) * 100),
                SourceCost: defender.GetHitPoints(),
                TargetDamage: Round(unitStrikeDamageValue * ((double)1 - probability)),
                TargetCost: defender.GetDamage(),
                DamageTypes: DamageTypes.None);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2991
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => owner is Troop troop ? new OffensiveStrength(Round(troop.GetAttack() * EntangleTouchAttack * EntangleStrengthFactor * AbilityRules.OffensiveStrengthScale), DamageTypes: DamageTypes.NonSpecific) : strength;

    // AoWAb.PAS:3035
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender) && attacker is CombatUnit attackerUnit)
        {
            float probability = CombatTouchRoleProbability(attackerUnit, target: defender);
            int hitPoints = defender.HitPoints;
            int strikeDamageValue = CombatObject.StrikeDamageValue(defender, target: attacker);
            return new AbilityDamageValues(
                SourceDamage: Round((double)((double)hitPoints * probability) * 100),
                SourceCost: defender.HitPoints,
                TargetDamage: Round(strikeDamageValue * ((double)1 - probability)),
                TargetCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: attacker.ProtectionTypes, immunityTypes: attacker.ImmunityTypes, damageTypes: CombatObject.MeleeDamageTypes(defender), damage: defender.GetDamage()),
                DamageTypes: DamageTypes.None);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2975
    public override int GetTouchAttack(int level) => EntangleTouchAttack;

    // AoWAb.PAS:2984
    public override bool CanTouch(CombatObject source, CombatObject target) => base.CanTouch(source, target) && source is CombatUnit && target is CombatUnit && !target.GetAbilityEnabled(AbilityId.Entangled);

    // AoWAb.PAS:2979. Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateEntangleCombatAction(source, target: target);
    }

    public EntangleCombatAction CreateEntangleCombatAction(CombatObject source, CombatObject target)
    {
        EntangleCombatAction result = new(null) { Holder = CreationHolder() };
        result.Initialize(successful: source is CombatUnit sourceUnit && CombatTouchRole(sourceUnit, target), sourceId: source.Id, targetId: target.Id);

        return result;
    }
}

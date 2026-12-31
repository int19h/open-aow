// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class WebAbility : TouchAbility
{
    // AoWAb.PAS:3008. The touch attack. The strength weight beside it is a different four.
    private const int WebTouchAttack = 4;

    // AoWAb.PAS:3026. The attack is multiplied by this factor in the offensive strength, after the touch attack.
    private const int WebStrengthFactor = 4;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool ScaleCombatDamage => false;

    // AoWAb.PAS:2806
    public WebAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Web)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_webText);
        // AoWAb.PAS:2811. AoWEPACK.dpl 0x5576A208 holds 0x0041 (Unit | UseItem).
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem;
    }

    // The touch only holds the target. It does no damage.
    public override bool FastBattleCanDecide(FastBattleCommand command) => false;

    // AoWAb.PAS:2901
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        WebCombatAction action = CreateWebCombatAction(source, target);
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

    // AoWAb.PAS:2842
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

    // AoWAb.PAS:2855
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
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

    // AoWAb.PAS:2833
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => owner is Troop troop ? new OffensiveStrength(Round(troop.GetAttack() * WebTouchAttack * WebStrengthFactor * AbilityRules.OffensiveStrengthScale), DamageTypes: DamageTypes.NonSpecific) : strength;

    // AoWAb.PAS:2878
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

    // AoWAb.PAS:2814
    public override int GetTouchAttack(int level) => WebTouchAttack;

    // AoWAb.PAS:2825
    public override bool CanTouch(CombatObject source, CombatObject target) => base.CanTouch(source, target) && source is CombatUnit && target is CombatUnit && !target.GetAbilityEnabled(AbilityId.Webbed);

    // AoWAb.PAS:2819. Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateWebCombatAction(source, target: target);
    }

    public WebCombatAction CreateWebCombatAction(CombatObject source, CombatObject target)
    {
        WebCombatAction result = new(null) { Holder = CreationHolder() };
        result.Initialize(successful: source is CombatUnit sourceUnit && CombatTouchRole(sourceUnit, target), sourceId: source.Id, targetId: target.Id);

        return result;
    }

    private static readonly string s_webText = "Web";
}

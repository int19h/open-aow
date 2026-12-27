// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Units;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class PossessAbility : TouchAbility
{
    // AoWAb.PAS:2627
    public PossessAbility(CustomNode? owner, EngineObject holder) : this(owner, holder: holder, abilityId: AbilityId.Possess)
    {
    }

    public PossessAbility(CustomNode? owner, EngineObject holder, AbilityId abilityId) : base(owner, holder: holder, abilityId: abilityId)
    {
        AbilityName = AbilityRules.TranslateResourceString(GetEngine(), S: s_possessText);
        SelectionTypes = AbilitySelectionTypes.Unit;
    }

    // AoWAb.PAS:2737
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        PossessCombatAction action = CreatePossessCombatAction(source, target);
        RefCountedInitialization.HandOffAndRelease(action, handOff: () =>
        {
            source.Combat.ExecuteCombatAction(action);
            if (!action.Successful)
            {
                StrikeCombatAction? strike = CombatObject.CreateStrikeCombatAction(target, target: source, defensive: true);
                if (strike is not null)
                {
                    RefCountedInitialization.HandOffAndRelease(strike, handOff: () => source.Combat.ExecuteCombatAction(strike));
                }
            }
        });
        return true;
    }

    // AoWAb.PAS:2673
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if (CanTouchUnit(attacker, target: defender) && !defender.GetImmunityTypes().Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            return Round((double)((double)defender.GetHitPoints() * probability) * 200);
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:2686
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouchUnit(attacker, target: defender) && !defender.GetImmunityTypes().Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            int hitPoints = defender.GetHitPoints();

            // { Original leaves both cost fields untouched on success. }
            return damageValues with
            {
                SourceDamage = Round((double)((double)hitPoints * probability) * 200),
                TargetDamage = attacker.GetAbilityEnabled(AbilityId.Possess) ? 0 : Round((double)((double)attacker.GetHitPoints() * probability) * 100),
                DamageTypes = DamageTypes.None
            };
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2664
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => owner is Troop troop ? new OffensiveStrength(Round(troop.GetAttack() * 25 * 0.1), DamageTypes: DamageTypes.NonSpecific) : strength;

    // AoWAb.PAS:2711
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender) && attacker is CombatUnit attackerUnit)
        {
            float probability = CombatTouchRoleProbability(attackerUnit, target: defender);
            int hitPoints = defender.HitPoints;
            return new AbilityDamageValues(
                SourceDamage: Round((double)((double)hitPoints * probability) * 200),
                SourceCost: hitPoints * 2,
                TargetDamage: attacker.GetAbilityEnabled(AbilityId.Possess) ? 0 : Round((double)((double)attacker.HitPoints * probability) * 100),
                TargetCost: defender.GetDamage(),
                DamageTypes: DamageTypes.None);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2635
    public override int GetTouchAttack(int level) => 5;

    // AoWAb.PAS:2646
    public override bool CanTouch(CombatObject source, CombatObject target) => base.CanTouch(source, target) && source is CombatUnit && target is CombatUnit targetUnit && !target.GetAbilityEnabled(AbilityId.Possess) && targetUnit.Troop.GetUnitType() != UnitType.Machine && targetUnit.Troop is not Leader;

    // AoWAb.PAS:2656
    public override bool CanTouchUnit(Troop source, Troop target)
    {
        bool result = base.CanTouchUnit(source, target);
        // { Original excludes humanoids here, but machines in CanTouch. }
        return result && !target.GetAbilityEnabled(AbilityId.Possess) && target.GetUnitType() != UnitType.Humanoid && target is not Leader;
    }

    // AoWAb.PAS:2640. Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        GetEngine().Random.Seed = GetEngine().StrategicMap.Random(16777215);
        return CreatePossessCombatAction(source, target: target);
    }

    public PossessCombatAction CreatePossessCombatAction(CombatObject source, CombatObject target)
    {
        PossessCombatAction result = new(null);
        return RefCountedInitialization.Run(result, initialize: () =>
        {
            result.Holder = CreationHolder();
            result.Initialize(successful: source is CombatUnit sourceUnit && CombatTouchRole(sourceUnit, target), sourceId: source.Id, targetId: target.Id);
        });
    }

    private static readonly string s_possessText = "Possess";
}

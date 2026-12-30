// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Session;
using Aow.Game.Units;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Abilities;

public class TurnUndeadAbility : TouchAbility
{
    // AoWAb.PAS:3204. The ability stops at this level. The expand cost below that level is flat.
    private const int MaximumLevel = 4;
    private const int ExpandCostBelowMaximum = 5;

    // AoWAb.PAS:3213.
    private const int SkillPointsPerLevel = 5;

    // AoWAb.PAS:3168. Offensive strength counts at most this much of the level's damage.
    // The attack factor is the rest of that product. The tenth is AbilityRules.OffensiveStrengthTenth.
    private const int StrengthDamageCap = 5;
    private const int StrengthAttackFactor = 4;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;

    // AoWAb.PAS:3121
    public TurnUndeadAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.TurnUndead)
    {
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.HeadItem | AbilitySelectionTypes.TorsoItem | AbilitySelectionTypes.DefenseItem | AbilitySelectionTypes.RingItem | AbilitySelectionTypes.UseItem | AbilitySelectionTypes.Editor;
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText);
        AbilityType = AbilityType.Combat;
    }

    // AoWAb.PAS:3191
    public override string GetName(AbilityOwner? owner) => GetLevelName(GetLevel(owner));

    // AoWAb.PAS:3146
    public override int GetLevel(AbilityOwner? owner)
    {
        if (owner is not null)
        {
            MultiLevelAbilityData? data = GetData(owner);
            return data is not null ? data.Level : 0;
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:3213
    public override int GetSkillPoints(AbilityOwner owner)
    {
        int result = GetLevel(owner);
        return result * SkillPointsPerLevel;
    }

    // AoWAb.PAS:3374
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        TurnUndeadCombatAction action = CreateTurnUndeadCombatAction(source, target);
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

    // AoWAb.PAS:3204
    public override bool CanExpand(AbilityOwner owner) => (owner.AbilitySelectionTypes & SelectionTypes) != AbilitySelectionTypes.None && GetLevel(owner) < MaximumLevel;

    // AoWAb.PAS:3199
    public override int ExpandCost(AbilityOwner owner)
    {
        int result = GetLevel(owner);
        return result < MaximumLevel ? ExpandCostBelowMaximum : 0;
    }

    // AoWAb.PAS:3195
    public override string ExpandName(AbilityOwner owner) => GetLevelName(GetLevel(owner) + 1);

    // AoWAb.PAS:3217
    public override bool Expand(AbilityOwner owner)
    {
        bool result = false;
        MultiLevelAbilityData? data = GetData(owner);
        if (data is null)
        {
            data = new MultiLevelAbilityData(null)
            {
                Holder = CreationHolder(),
                LevelAbilityId = (ushort)AbilityId.Value,
                Level = 1
            };
            owner.AddOwnAbility(this);
            owner.AddAbilityData(data);
            return true;
        }
        else
        {
            if (data.Level != MaximumLevel)
            {
                result = true;
                data.Level = (byte)(data.Level + 1);
            }
        }

        return result;
    }

    // AoWAb.PAS:3238
    public override bool Remove(AbilityOwner owner)
    {
        MultiLevelAbilityData? data = GetData(owner);
        if (data is not null)
        {
            if (data.Level == 1)
            {
                owner.RemoveOwnAbility(AbilityId);
                owner.RemoveAbilityData(data);
            }
            else
            {
                data.Level = (byte)(data.Level - 1);
            }
        }
        else
        {
            owner.RemoveOwnAbility(AbilityId);
            return false;
        }

        return true;
    }

    // AoWAb.PAS:3293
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

    // AoWAb.PAS:3305
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouchUnit(attacker, target: defender) && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            float probability = TouchRoleProbability(attacker, target: defender);
            int hitPoints = defender.GetHitPoints();
            int unitStrikeDamageValue = Troop.UnitStrikeDamageValue(defender, target: attacker);
            return new AbilityDamageValues(
                SourceCost: hitPoints,
                SourceDamage: Round((double)((double)hitPoints * probability) * 100),
                TargetDamage: Round(unitStrikeDamageValue * ((double)1 - probability)),
                TargetCost: AbilityRules.StatisticsToMaxDamage(protectionTypes: attacker.ProtectionTypes, damageTypes: Engine.GamePack.AbilityControl.GetAbility<StrikeAbility>(AbilityId.Strike).GetDamageTypes(defender), immunityTypes: attacker.ImmunityTypes, damage: defender.GetDamage()),
                DamageTypes: DamageTypes.Holy);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3168
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        if (owner is Troop troop)
        {
            int damage = GetTurnUndeadDamage(GetLevel(troop));
            if (damage > StrengthDamageCap)
            {
                damage = StrengthDamageCap;
            }

            // { Original reports death damage here, although the attack deals holy damage. }
            return new OffensiveStrength(Round(troop.GetAttack() * StrengthAttackFactor * damage * AbilityRules.OffensiveStrengthTenth), DamageTypes: DamageTypes.Death);
        }

        return strength;
    }

    // The prediction does not test the immunity, and the damage is holy (AoWAb.PAS:3331).
    public override bool FastBattleCanDecide(FastBattleCommand command)
        => command.Target?.ImmunityTypes.Contains(DamageTypes.Holy) != true;

    // AoWAb.PAS:3331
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
                DamageTypes: DamageTypes.Holy);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3282
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
    {
        int level = GetLevel(owner);
        return new AbilityCombatInfo(
            TargetTypes: CombatTargetTypes.Enemy,
            Attack: (sbyte)GetTouchAttack(level),
            Damage: (sbyte)GetTurnUndeadDamage(level),
            DamageTypes: DamageTypes.Holy,
            RepeatCount: 1);
    }

    // AoWAb.PAS:3260
    public override int GetTouchAttack(int level)
    {
        return level switch
        {
            1 => 4,
            2 => 5,
            3 => 6,
            4 => 7,
            _ => 4,
        };
    }

    // AoWAb.PAS:3137
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        bool result = base.CanTouch(source, target);
        return result
            ? source is CombatUnit && target is CombatUnit targetUnit && targetUnit.Troop.UnitType is UnitType.Humanoid or UnitType.Creature && (targetUnit.Troop.GetRace() == RaceNumber.Undead || targetUnit.Troop.GetAbilityEnabled(AbilityId.Animated))
            : result;
    }

    // AoWAb.PAS:3130
    public override bool CanTouchUnit(Troop source, Troop target)
    {
        bool result = base.CanTouchUnit(source, target);
        if (result)
        {
            UnitType unitType = target.UnitType;
            return unitType is UnitType.Humanoid or UnitType.Creature && (target.GetRace() == RaceNumber.Undead || target.GetAbilityEnabled(AbilityId.Animated));
        }

        return result;
    }

    // AoWAb.PAS:3181
    public string GetLevelName(int level)
    {
        return level switch
        {
            0 => AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText),
            1 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText)} I",
            2 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText)} II",
            3 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText)} III",
            4 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.TurnUndeadText)} IV",
            _ => "",
        };
    }

    // AoWAb.PAS:3271
    public int GetTurnUndeadDamage(int level)
    {
        return level switch
        {
            1 => 4,
            2 => 5,
            3 => 6,
            4 => 7,
            _ => 0,
        };
    }

    // AoWAb.PAS:3356. Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateTurnUndeadCombatAction(source, target: target);
    }

    public TurnUndeadCombatAction CreateTurnUndeadCombatAction(CombatObject source, CombatObject target)
    {
        // { These eliminated copies preserve the original saved registers. }
        TurnUndeadCombatAction action = new(null) { Holder = CreationHolder() };
        if (HitChance.HitRole(source.GetAttack() - target.GetDefense(), engine: Engine))
        {
            int level = source.GetAbilityLevel(AbilityId);
            action.Generate(damage: GetTurnUndeadDamage(level), source: source, target: target, attack: GetTouchAttack(level), damageTypes: DamageTypes.Holy, damageMode: 1);
        }
        else
        {
            action.SourceId = source.Id;
            action.TargetId = target.Id;
        }

        return action;
    }

    // AoWAb.PAS:3164
    public override EngineClass AbilityDataClass() => AbilityRules.MultiLevelDataClass;

    public MultiLevelAbilityData? GetData(AbilityOwner owner) => owner.FindAbilityData<MultiLevelAbilityData>(AbilityId);

}

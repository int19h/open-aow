// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Session;
using Aow.Game.Units;

using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Magic.Abilities;

public class HealingAbility : TouchAbility
{
    // AoWAb.PAS:3707. One healing touch restores at most this many hits. Dispel, High Prayer and Remedy use the same amount.
    internal const int HealHitsPerCast = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;

    // AoWAb.PAS:3616
    public HealingAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Healing)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_healingText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem | AbilitySelectionTypes.Editor;
        AbilityType = AbilityType.Enhancement;
    }

    // AoWAb.PAS:3663
    public override string GetName(AbilityOwner? owner)
    {
        if (owner is null || GetEnabled(owner))
        {
            return AbilityName;
        }
        else
        {
            string used = AbilityRules.TranslateResourceString(Engine, text: GameText.UsedText);
            return $"{AbilityName} ({LowerCase(used)})";
        }
    }

    // AoWAb.PAS:3640
    public override bool GetEnabled(AbilityOwner owner)
    {
        bool result = owner.HasOwnAbility(AbilityId);
        if (result)
        {
            HealingAbilityData? data = GetData(owner);
            return data is null || data.Enabled;
        }

        return result;
    }

    // AoWAb.PAS:3624
    public override AbilityControlTypes GetControlType(AbilityOwner owner) => AbilityControlTypes.Action | AbilityControlTypes.CombatAction;

    // AoWAb.PAS:3801
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        AbilityDamageValues values = default;
        for (int i = 0, last = commands.SourceSide.Count - 1; i <= last; i++)
        {
            CombatObject target = commands.SourceSide[i];
            if (target.IsEnabled && CanTouch(commands.Source, target))
            {
                values = FastBattleGetDamageValues(commands.Source, defender: target, wallSituation: WallSituation.None, damageValues: values);
                if (values.SourceDamage != 0)
                {
                    FastBattleCommand command = new(AbilityId)
                    {
                        Target = target,
                        SourceDamageValue = values.SourceDamage,
                        TargetDamageValue = 0,
                        ExpectedDamageValue = AbilityRules.DamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: 0, commands.Source, target),
                        MoveCost = 0
                    };
                    commands.Add(command);
                }
            }
        }
    }

    // AoWAb.PAS:3789
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        HealingCombatAction action = CreateHealingCombatAction(source, target);
        source.Combat.ExecuteCombatAction(action);
        return true;
    }

    // AoWAb.PAS:3654
    public override void NewTurn(AbilityOwner owner, PlayerId player)
    {
        if (owner is Troop troop && troop.Player == player)
        {
            SetEnabled(owner, isEnabled: true);
        }
    }

    // AoWAb.PAS:3827
    public override Verdict Activate(AbilityOwner owner)
    {
        Verdict verdict = CanActivate(owner);
        if (verdict.IsAllowed)
        {
            Troop? troop = owner as Troop;
            string healing = AbilityRules.TranslateResourceString(Engine, text: s_healingText);
            HealingUnitSelector selector = new(this)
            {
                Caption = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.SelectUnitFormat), arguments: [healing]),
            };
            UnitSelectionActivation activation = new(null)
            {
                Holder = CreationHolder(),
                AbilityId = AbilityId,
                Unit = troop,
                UnitSelector = selector,
            };
            try
            {
                if (troop is { Owner: IHeroHolder })
                {
                    using UnitUserList empty = new(null) { Holder = CreationHolder() };
                    selector.Setup(troop, empty.Units);
                }
                else if (troop is not null)
                {
                    selector.Setup(troop, units: troop.OwnerUnits);
                }
            }
            catch
            {
                TeardownSequence.RunRelease(name: "ability activation", release: activation.Dispose);
                throw;
            }

            Engine.StrategicMap.OnAbilityActivated(activation);
        }

        return verdict;
    }

    // AoWAb.PAS:3670
    public override bool Remove(AbilityOwner owner)
    {
        bool result = base.Remove(owner);
        if (result)
        {
            owner.RemoveAbilityDataId(AbilityId);
        }

        return result;
    }

    // AoWAb.PAS:3707
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if (!defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            int result = defender.Hits - defender.GetHitPoints();
            if (result > HealHitsPerCast)
            {
                result = HealHitsPerCast;
            }

            return result * 100;
        }

        return 0;
    }

    // AoWAb.PAS:3718
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            int lostHitPoints = Math.Min(defender.Hits - defender.GetHitPoints(), val2: HealHitsPerCast);
            return new AbilityDamageValues(
                SourceDamage: lostHitPoints * 100,
                SourceCost: lostHitPoints,
                TargetDamage: 0,
                TargetCost: 0,
                DamageTypes: DamageTypes.NonSpecific);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3738
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender))
        {
            int hitPoints = GetHealHitPoints(defender);
            return new AbilityDamageValues(
                SourceCost: hitPoints,
                SourceDamage: hitPoints * 100,
                TargetDamage: 0,
                TargetCost: 0,
                DamageTypes: DamageTypes.NonSpecific);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:3702
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
        => base.GetCombatInfo(owner, info) with { TargetTypes = CombatTargetTypes.Friend };

    // AoWAb.PAS:3693
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        bool result = base.CanTouch(source, target);
        return result
            ? source is CombatUnit && target is CombatUnit targetUnit && targetUnit.Troop.UnitType is UnitType.Humanoid or UnitType.Creature && (target.Hits != target.HitPoints || target.GetAbilityEnabled(AbilityId.Poisoned) || target.GetAbilityEnabled(AbilityId.HolyFear) || target.GetAbilityEnabled(AbilityId.Panicked))
            : result;
    }

    // AoWAb.PAS:3685
    public override bool CanTouchUnit(Troop source, Troop target)
    {
        bool result = base.CanTouchUnit(source, target);
        if (result)
        {
            UnitType unitType = target.UnitType;
            return unitType is UnitType.Humanoid or UnitType.Creature && (target.Hits != target.GetHitPoints() || target.GetAbilityEnabled(AbilityId.Poisoned) || target.GetAbilityEnabled(AbilityId.HolyFear) || target.GetAbilityEnabled(AbilityId.Panicked));
        }

        return result;
    }

    // AoWAb.PAS:3628
    public void SetEnabled(AbilityOwner owner, bool isEnabled)
    {
        HealingAbilityData? data = GetData(owner);
        if (data is null)
        {
            data = new HealingAbilityData(null) { Holder = CreationHolder() };
            owner.AddAbilityData(data);
        }

        data.Enabled = isEnabled;
    }

    // AoWAb.PAS:3675
    public int GetHealHitPoints(CombatObject target)
    {
        int result = target.Hits - target.HitPoints;
        return result > HealHitsPerCast ? HealHitsPerCast : result;
    }

    // AoWAb.PAS:3680. The ranged event already drew its random value.
    public override CombatAction CreateRangedCombatAction(CombatUnit source, CombatUnit target)
        => CreateHealingCombatAction(source, target: target);

    // Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateHealingCombatAction(source, target: target);
    }

    public HealingCombatAction CreateHealingCombatAction(CombatObject source, CombatObject target)
    {
        HealingCombatAction result = new(null) { Holder = CreationHolder() };
        result.Initialize(source.Id, targetId: target.Id);

        return result;
    }

    // AoWAb.PAS:3760
    public bool HealUnit(Troop troop)
    {
        bool result = false;
        if (troop.Hits != troop.GetHitPoints())
        {
            int hitPoints = troop.Hits - troop.GetHitPoints();
            if (hitPoints > HealHitsPerCast)
            {
                hitPoints = HealHitsPerCast;
            }

            troop.SetHitPoints((sbyte)(troop.GetHitPoints() + (sbyte)hitPoints));
            result = true;
        }

        if (troop.GetAbilityEnabled(AbilityId.Poisoned))
        {
            _ = troop.RemoveAbility(AbilityId.Poisoned);
            result = true;
        }

        if (troop.GetAbilityEnabled(AbilityId.HolyFear))
        {
            _ = troop.RemoveAbility(AbilityId.HolyFear);
            result = true;
        }

        if (troop.GetAbilityEnabled(AbilityId.Panicked))
        {
            _ = troop.RemoveAbility(AbilityId.Panicked);
            result = true;
        }

        troop.Changed();
        return result;
    }

    // AoWAb.PAS:3659
    public override EngineClass AbilityDataClass() => s_healingDataClass;

    public HealingAbilityData? GetData(AbilityOwner owner) => owner.FindAbilityData<HealingAbilityData>(AbilityId);

    private static readonly EngineClass s_healingDataClass = EngineClass.Of<HealingAbilityData>();
    private static readonly string s_healingText = "Healing";

}

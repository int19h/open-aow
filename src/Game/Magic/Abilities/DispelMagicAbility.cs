// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Rtl;

using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Magic.Abilities;

public class DispelMagicAbility : TouchAbility
{
    // AoWAb.PAS:4139. This ability stops at level three.
    private const int MaxLevel = 3;

    // The original values a dispel with a copy of the healing formula.
    private const int DispelHitCap = 5;

    // AoWAb.PAS:4148.
    private const int SkillPointsPerLevel = 5;

    // AoWAb.PAS:4083. Mana is this base plus this many for each level.
    private const int DispelManaPerLevel = 10;
    private const int DispelManaBase = 20;

    // AoWAb.PAS:4135.
    private const int ExpandCostAmount = 5;

    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool ScaleCombatDamage => false;

    // AoWAb.PAS:4040
    public DispelMagicAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.DispelMagic)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.UseItem | AbilitySelectionTypes.Editor;
        AbilityType = AbilityType.Enhancement;
    }

    // AoWAb.PAS:4129
    public override string GetName(AbilityOwner? owner)
    {
        string result = GetLevelName(GetLevel(owner));
        return owner is not null && !GetEnabled(owner)
            ? $"{result} ({LowerCase(AbilityRules.TranslateResourceString(Engine, text: GameText.UsedText))})"
            : result;
    }

    // AoWAb.PAS:4096
    public override int GetLevel(AbilityOwner? owner)
    {
        if (owner is not null)
        {
            if (owner.HasOwnAbility(AbilityId.DispelMagic))
            {
                DispelMagicAbilityData? data = GetData(owner);
                return data is not null ? data.Level : 1;
            }
            else
            {
                return 0;
            }
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:4064
    public override bool GetEnabled(AbilityOwner owner)
    {
        bool result = owner.HasOwnAbility(AbilityId);
        if (result)
        {
            DispelMagicAbilityData? data = GetData(owner);
            return data is null || data.Enabled;
        }

        return result;
    }

    // AoWAb.PAS:4148
    public override int GetSkillPoints(AbilityOwner owner)
    {
        int result = GetLevel(owner);
        return result * SkillPointsPerLevel;
    }

    // AoWAb.PAS:4048
    public override AbilityControlTypes GetControlType(AbilityOwner owner) => AbilityControlTypes.Action | AbilityControlTypes.CombatAction;

    // AoWAb.PAS:4275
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

    // AoWAb.PAS:4262
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        FastBattleValidateMoveOutsideWall(source, target);
        if (source is CombatUnit sourceUnit)
        {
            DispelMagicAbilityCombatAction action = new(null) { Holder = CreationHolder() };
            action.Generate(source, target, dispelMana: GetDispelMana(sourceUnit.Troop));
            source.Combat.ExecuteCombatAction(action);
        }

        return true;
    }

    // AoWAb.PAS:4087
    public override void NewTurn(AbilityOwner owner, PlayerId player)
    {
        if (owner is Troop troop && troop.Player == player)
        {
            SetEnabled(owner, isEnabled: true);
        }
    }

    // AoWAb.PAS:4311
    public override Verdict Activate(AbilityOwner owner)
    {
        Verdict verdict = CanActivate(owner);
        if (verdict.IsAllowed)
        {
            Troop? troop = owner as Troop;
            string dispelMagic = AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText);
            DispelMagicAbilityUnitSelector selector = new(this)
            {
                Caption = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.SelectUnitFormat), arguments: [dispelMagic]),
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

    // AoWAb.PAS:4139
    public override bool CanExpand(AbilityOwner owner) => (owner.AbilitySelectionTypes & SelectionTypes) != AbilitySelectionTypes.None && GetLevel(owner) < MaxLevel;

    // AoWAb.PAS:4135
    public override int ExpandCost(AbilityOwner owner) => ExpandCostAmount;

    // AoWAb.PAS:4125
    public override string ExpandName(AbilityOwner owner) => GetLevelName(GetLevel(owner) + 1);

    // AoWAb.PAS:4152
    public override bool Expand(AbilityOwner owner)
    {
        bool result = false;
        DispelMagicAbilityData? data = GetData(owner);
        if (data is null)
        {
            data = new DispelMagicAbilityData(null)
            {
                Holder = CreationHolder(),
                Level = 1,
                Enabled = true
            };
            owner.AddOwnAbility(this);
            owner.AddAbilityData(data);
            return true;
        }
        else
        {
            if (data.Level != MaxLevel)
            {
                result = true;
                data.Level = (data.Level + 1).TruncateToByte();
                // { Original skips level one when upgrading data created by SetEnabled. }
                if (data.Level == 1)
                {
                    data.Level = 2;
                }
            }
        }

        return result;
    }

    // AoWAb.PAS:4175
    public override bool Remove(AbilityOwner owner)
    {
        DispelMagicAbilityData? data = GetData(owner);
        if (data is not null)
        {
            if (data.Level == 1)
            {
                owner.RemoveOwnAbility(AbilityId);
                owner.RemoveAbilityData(data);
            }
            else
            {
                data.Level = (data.Level - 1).TruncateToByte();
            }
        }
        else
        {
            owner.RemoveOwnAbility(AbilityId);
            return false;
        }

        return true;
    }

    // AoWAb.PAS:4209
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        // { Original evaluates dispelling with the healing hit-point formula. }
        if (!defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            int result = defender.Hits - defender.GetHitPoints();
            if (result > DispelHitCap)
            {
                result = DispelHitCap;
            }

            return result * 100;
        }

        return 0;
    }

    // AoWAb.PAS:4221
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        // { Original evaluates dispelling with the healing hit-point formula. }
        if (wallSituation == WallSituation.None && !defender.ImmunityTypes.Contains(DamageTypes.NonSpecific))
        {
            int lostHitPoints = Math.Min(defender.Hits - defender.GetHitPoints(), val2: DispelHitCap);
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

    // AoWAb.PAS:4242
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && CanTouch(attacker, target: defender))
        {
            // { Original assigns zero benefit, so its prefetch loop emits no commands. }
            return new AbilityDamageValues(SourceDamage: 0, SourceCost: 0, TargetDamage: 0, TargetCost: 0, DamageTypes: DamageTypes.NonSpecific);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:4078
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
        => base.GetCombatInfo(owner, info) with { TargetTypes = CombatTargetTypes.Friend | CombatTargetTypes.Enemy };

    // AoWAb.PAS:4202
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        bool result = base.CanTouch(source, target);
        return result
            ? source is CombatUnit && target is CombatUnit targetUnit && targetUnit.Troop.CanDispelEnchantment(source.Player)
            : result;
    }

    // AoWAb.PAS:4197
    public override bool CanTouchUnit(Troop source, Troop target) => base.CanTouchUnit(source, target) && target.CanDispelEnchantment(source.Player);

    // AoWAb.PAS:4052
    public void SetEnabled(AbilityOwner owner, bool isEnabled)
    {
        DispelMagicAbilityData? data = GetData(owner);
        if (data is null)
        {
            data = new DispelMagicAbilityData(null) { Holder = CreationHolder() };
            owner.AddAbilityData(data);
        }

        data.Enabled = isEnabled;
    }

    // AoWAb.PAS:4083
    public int GetDispelMana(AbilityOwner owner) => (GetLevel(owner) * DispelManaPerLevel) + DispelManaBase;

    // AoWAb.PAS:4116
    public string GetLevelName(int level)
    {
        return level switch
        {
            0 => AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText),
            1 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText)} I",
            2 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText)} II",
            3 => $"{AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText)} III",
            _ => "",
        };
    }

    // AoWAb.PAS:4301. The ranged event already drew its random value.
    public override CombatAction CreateRangedCombatAction(CombatUnit source, CombatUnit target)
        => CreateCombatAction(source, target: target);

    // Draws the random value the touch event used to draw, then builds the action.
    public override CombatAction CreateTouchMoveCombatAction(CombatUnit source, CombatUnit target)
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        return CreateCombatAction(source, target: target);
    }

    public DispelMagicAbilityCombatAction CreateCombatAction(CombatUnit source, CombatObject target)
    {
        DispelMagicAbilityCombatAction result = new(null) { Holder = CreationHolder() };
        result.Generate(source, target, dispelMana: GetDispelMana(source.Troop));
        bool isSuccessful = source.Side == target.Side || CombatTouchRole(source, target);
        if (!isSuccessful)
        {
            result.EnchantmentIds.Clear();
        }

        return result;
    }

    // AoWAb.PAS:4092
    public override EngineClass AbilityDataClass() => s_dispelMagicDataClass;

    public DispelMagicAbilityData? GetData(AbilityOwner owner) => owner.FindAbilityData<DispelMagicAbilityData>(AbilityId);

    private static readonly EngineClass s_dispelMagicDataClass = EngineClass.Of<DispelMagicAbilityData>();

}

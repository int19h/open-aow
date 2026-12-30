// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using static Aow.Rtl.DelphiAssert;

namespace Aow.Game.Magic.Abilities;

public class UnitEnchantmentAbility : AdjustableAbility
{
    // PassiveAb.pas:1198. Blessed, fury and dark gift start from this priority, then add the unit level.
    protected const int CommonEnchantmentUpkeep = 200;

    // PassiveAb.pas:1112. A leader shifts the upkeep priority by this much. Fury subtracts it and the others add it.
    protected const int LeaderUpkeepAdjustment = 50;

    // AoWAb.PAS:601
    public UnitEnchantmentAbility(CustomNode? owner, EngineObject holder, AbilityId abilityId) : base(owner, holder: holder, abilityId: abilityId)
    {
        AbilityType = AbilityType.Enchantment;
        SelectionTypes = AbilitySelectionTypes.None;
    }

    // AoWAb.PAS:613
    public override string GetName(AbilityOwner? owner)
    {
        if (owner is not null)
        {
            switch (DurationMode)
            {
                case DurationMode.CombatTurn:
                    // Every enchantment that counts turns has a duration. For a save without one the label shows
                    // the stored number, as in the original.
                    int duration2 = CountDomain.WholeOrByte(GetDuration(owner) ?? CountDomain.StoredForEver);
                    int totalDuration2 = TotalDuration ?? CountDomain.StoredForEver;
                    string formattedText = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.DurationCombatTurnFormat), arguments: [duration2.ToString(CultureInfo.InvariantCulture), totalDuration2.ToString(CultureInfo.InvariantCulture)]);
                    return $"{base.GetName(owner)} {formattedText}";
                case DurationMode.EntireCombat:
                    string name = base.GetName(owner);
                    string durationEntireCombat = AbilityRules.TranslateResourceString(Engine, text: GameText.DurationEntireCombatText);
                    return $"{name} {durationEntireCombat}";
                case DurationMode.None:
                case DurationMode.Day:
                default:
                    return base.GetName(owner);
            }
        }
        else
        {
            return base.GetName(owner);
        }
    }

    // AoWAb.PAS:637
    public override string GetSourceName(AbilityOwner owner)
    {
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            UnitEnchantmentAbilityData data = owner.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId);
            Troop? source = strategicMap.UnitControl.FindUnit(data.Enchantment.UnitId);
            // { Original also reports player zero as unknown. }
            return data.Enchantment.Source <= 0
                ? AbilityRules.TranslateResourceString(Engine, text: GameTables.UnknownText)
                : source is not null && PlayerIdExtensions.ToOriginal(source.Player) == data.Enchantment.Source
                    ? AbilityRules.TranslateResourceString(Engine, text: GameText.ManaText)
                    // A map with fixed leaders can have a player without one (deviations.md section 142).
                    : strategicMap.Players[data.Enchantment.Source].Leader?.HeroName
                        ?? AbilityRules.TranslateResourceString(Engine, text: GameTables.UnknownText);
        }
        else
        {
            return AbilityRules.TranslateResourceString(Engine, text: GameTables.UnknownText);
        }
    }

    // AoWAb.PAS:668
    public override bool Expand(AbilityOwner owner)
    {
        if (owner is not Troop troop)
        {
            // { Preserve the original assertion diagnostic. }
            Assert(false, message: "Assertion failure", file: "D:\\AoWDev\\AoWE\\inc\\AoWAb.PAS", line: 46175);
            return false;
        }
        UnitEnchantmentAbilityData? data = owner.FindAbilityData<UnitEnchantmentAbilityData>(AbilityId);
        if (data is null)
        {
            if (troop.UnitId <= 0)
            {
                // { Preserve the original assertion diagnostic. }
                Assert(false, message: "Assertion failure", file: "D:\\AoWDev\\AoWE\\inc\\AoWAb.PAS", line: 46181);
            }

            data = new UnitEnchantmentAbilityData(null)
            {
                Holder = CreationHolder(),
                EnchantmentAbilityId = (ushort)AbilityId.Value,
                EnchantmentDuration = CountDomain.FitSignedDuration(TotalDuration)
            };
            UnitEnchantment enchantment = CreateEnchantment();
            data.Enchantment = enchantment;
            enchantment.EnchantmentAbilityId = AbilityId;
            enchantment.UnitId = troop.UnitId;
            owner.AddOwnAbility(this);
            owner.AddAbilityData(data);
            return true;
        }
        else
        {
            data.EnchantmentDuration = CountDomain.FitSignedDuration(TotalDuration);
        }

        return false;
    }

    // AoWAb.PAS:694
    public override bool Remove(AbilityOwner owner)
    {
        UnitEnchantmentAbilityData? data = owner.FindAbilityData<UnitEnchantmentAbilityData>(AbilityId);
        if (data is not null)
        {
            // The removal runs for the owner's engine, and a guard on the global map tests that engine's map.
            StrategicMap? strategicMap = owner.FindEngine()?.StrategicMapOrNull;
            if (strategicMap is not null && data.Enchantment.Source > Enchantment.NoSource)
            {
                _ = strategicMap.Players[data.Enchantment.Source].MagicControl.UnregisterEnchantment(data.Enchantment);
            }

            owner.RemoveOwnAbility(AbilityId);
            owner.RemoveAbilityData(data);
        }
        else
        {
            owner.RemoveOwnAbility(AbilityId);
            return false;
        }

        return true;
    }

    // AoWAb.PAS:970
    public override void NewCombatTurn(CombatObject combatObject, CombatPlayerId combatPlayer)
    {
        if (DurationMode == DurationMode.CombatTurn)
        {
            // The combat object runs its own abilities, so it has an ability owner.
            UnitEnchantmentAbilityData? data = combatObject.AbilityOwner!.FindAbilityData<UnitEnchantmentAbilityData>(AbilityId);
            if (data is not null)
            {
                if (data.EnchantmentDuration is { } turns && turns > 0 && data.CountsTurnsOf(combatPlayer))
                {
                    data.EnchantmentDuration = CountDomain.StepDownByte(turns);
                    if (data.EnchantmentDuration == 0)
                    {
                        // The combat object runs its own abilities, so it has an ability owner.
                        _ = combatObject.AbilityOwner!.RemoveAbility(AbilityId);
                    }
                }
            }
            else
            {
                // The combat object runs its own abilities, so it has an ability owner.
                _ = combatObject.AbilityOwner!.RemoveAbility(AbilityId);
            }
        }
    }

    // AoWAb.PAS:777
    public override void CombatDone(CombatObject combatObject)
    {
        switch (DurationMode)
        {
            case DurationMode.CombatTurn:
            case DurationMode.EntireCombat:
                // The combat object runs its own abilities, so it has an ability owner.
                _ = combatObject.AbilityOwner!.RemoveAbility(AbilityId);
                break;
            case DurationMode.None:
            case DurationMode.Day:
            default:
                break;
        }
    }

    // AoWAb.PAS:714. An enchantment of a unit counts the turns of a battle or nothing. The original also counts
    // days here (AoWAb.PAS:943), and no enchantment of it asks for that.
    public virtual DurationMode DurationMode => DurationMode.None;

    // AoWAb.PAS:933. Null is permanent.
    public virtual int? GetDuration(AbilityOwner owner)
    {
        UnitEnchantmentAbilityData? data = owner.FindAbilityData<UnitEnchantmentAbilityData>(AbilityId);
        return data is null ? 0 : data.EnchantmentDuration is { } turns ? CountDomain.WholeOrByte(turns) : null;
    }

    // AoWAb.PAS:608
    public virtual int GetAIUpkeepPriority(AbilityOwner owner) => 0;

    // AoWAb.PAS:730. Null is permanent.
    public virtual int? TotalDuration => null;

    // AoWAb.PAS:663
    public virtual UnitEnchantment CreateEnchantment() => new(null) { Holder = CreationHolder() };

    // AoWAb.PAS:658
    public override EngineClass AbilityDataClass() => EngineClass.Of<UnitEnchantmentAbilityData>();

}

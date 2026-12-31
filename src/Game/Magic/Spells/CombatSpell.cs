// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// combat statistics (attack, damage, types, repeats, range, radius, targets). damage mode
public class CombatSpell : Spell
{
    // CombatSpells.pas:780. How far a spell reaches past the round, by its range.
    private const int LongSpellRange = 12;
    private const int LongSpellDistanceBonus = 4;
    private const int MediumSpellRange = 8;
    private const int MediumSpellDistanceBonus = 2;
    private const int UnlimitedSpellDistanceBonus = 8;

    // CombatSpells.pas:716. At this range or farther a wall does not count.
    private const int WallIgnoredRange = 8;

    public SpellCombatInfo CombatInfo { get; protected init; }

    public int DamageMode { get; protected init; }

    // CombatSpells.pas:632
    public CombatSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId)
    {
        SpellType = SpellType.Combat;
        SpellControlTypes = SpellControlTypes.Combat;
        CombatInfo = new SpellCombatInfo { Radius = 1, TargetTypes = CombatTargetTypes.Enemy };
        CastDuration = 5;
        DamageMode = 0;
    }

    // CombatSpells.pas:655
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        CombatSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId };
        action.Generate(source, target, CombatInfo.Attack, CombatInfo.Damage, CombatInfo.DamageTypes, DamageMode);
        if (chargeMana && source is CombatUnit sourceUnit)
        {
            action.ManaCost = sourceUnit.Troop.CastingMana(this);
        }

        return action;
    }

    // CombatSpells.pas:643
    public override SpellCombatInfo GetCombatInfo(Troop? source) => CombatInfo;

    // CombatSpells.pas:648
    public override int GetCombatDamageValue(CombatObject source, CombatObject target)
    {
        int hitPoints = target.HitPoints;
        int defense = target.GetDefense();
        int resistance = target.GetResistance();
        DamageTypes immunityTypes = target.ImmunityTypes;
        DamageTypes protectionTypes = target.ProtectionTypes;
        return AbilityRules.StatisticsToLimitedDamageValue(CombatInfo.Attack, CombatInfo.Damage, CombatInfo.DamageTypes, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes) * CombatInfo.RepeatCount;
    }

    // CombatSpells.pas:668
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target)
    {
        DamageTypes protection = target.ProtectionTypes;
        DamageTypes immunity = target.ImmunityTypes;
        int hitPoints = target.HitPoints;
        int resistance = target.GetResistance();
        // Mode 1 uses the resistance in place of the defense.
        int defense = DamageMode == 1 ? resistance : target.GetDefense();
        int damage = AbilityRules.StatisticsToLimitedDamageValue(CombatInfo.Attack, CombatInfo.Damage, CombatInfo.DamageTypes, maximum: hitPoints, defense, resistance, immunityTypes: immunity, protectionTypes: protection);
        int maximumDamage = AbilityRules.StatisticsToMaxDamage(CombatInfo.Damage, CombatInfo.DamageTypes, immunityTypes: protection, protectionTypes: immunity);
        return new AbilityDamageValues(
            SourceDamage: damage * CombatInfo.RepeatCount,
            SourceCost: maximumDamage * CombatInfo.RepeatCount,
            TargetDamage: 0,
            TargetCost: 0,
            DamageTypes: CombatInfo.DamageTypes);
    }

    // CombatSpells.pas:754
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        Troop? hero = commands.Source is CombatUnit sourceUnit ? sourceUnit.Troop : null;
        if (hero is not null && hero.CanCastSpellInstantly(SpellId, mana: CastingManaWithOriginalSlip).IsAllowed)
        {
            int distance = commands.Combat.RoundDistance;
            if (CombatInfo.Range == SpellCombatInfo.UnlimitedRange)
            {
                distance += UnlimitedSpellDistanceBonus;
            }
            else
            {
                if (CombatInfo.Range >= LongSpellRange)
                {
                    distance += LongSpellDistanceBonus;
                }
                else
                {
                    if (CombatInfo.Range >= MediumSpellRange)
                    {
                        distance += MediumSpellDistanceBonus;
                    }
                }
            }

            AbilityDamageValues values = default;
            for (int i = 0, last = commands.TargetSide.Count - 1; i <= last; i++)
            {
                CombatObject target = commands.TargetSide[i];
                if (target.IsEnabled && target.FastBattleRoundDistance() <= distance)
                {
                    values = FastBattleGetDamageValues(wallSituation: commands.Source.Combat.GetWallSituation(commands.Source, target), source: commands.Source, target: target, values: values);
                    if (values.SourceDamage != 0)
                    {
                        FastBattleSpellCommand command = new(AbilityId.SpellCasting, creator: this)
                        {
                            Target = commands.TargetSide[i],
                            MoveCost = 1,
                            SpellId = SpellId,
                            ExpectedDamageValue = AbilityRules.DamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: values.TargetDamage, commands.Source, target)
                        };
                        commands.Add(command);
                    }
                }
            }
        }
    }

    // CombatSpells.pas:791
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch gives every spell command its target.
        CombatObject target = command.Target!;
        CombatAction? action;
        for (int repeatIndex = 0, last = CombatInfo.RepeatCount - 1; repeatIndex <= last; repeatIndex++)
        {
            if (!target.Status.Contains(CombatObjectStatuses.Destroyed))
            {
                action = CreateCombatAction(source, target, chargeMana: repeatIndex == 0);
                source.Combat.ExecuteCombatAction(action);
            }
        }

        if (CombatInfo.Radius > 1)
        {
            Battle combat = source.Combat;
            List<CombatObject> targets = [];
            int distance = combat.RoundDistance;
            if (CombatInfo.Range == SpellCombatInfo.UnlimitedRange)
            {
                distance += UnlimitedSpellDistanceBonus;
            }
            else
            {
                if (CombatInfo.Range >= LongSpellRange)
                {
                    distance += LongSpellDistanceBonus;
                }
                else
                {
                    if (CombatInfo.Range >= MediumSpellRange)
                    {
                        distance += MediumSpellDistanceBonus;
                    }
                }
            }

            CombatObject other;
            for (int objectIndex = combat.Sides[(int)target.Side].Count - 1; objectIndex >= 0; objectIndex--)
            {
                CombatSideIndex side = target.Side;
                other = combat.Sides[(int)side][objectIndex];
                bool isAffected = other != target && other.IsEnabled && other.Position >>> 4 == target.Position >>> 4 && distance >= other.FastBattleRoundDistance();
                if (isAffected)
                {
                    DamageTypes immunityTypes = other.ImmunityTypes;
                    isAffected = (CombatInfo.DamageTypes & ~immunityTypes) != DamageTypes.None;
                }

                if (isAffected)
                {
                    targets.Add(other);
                }
            }

            // { Original shifts Random(4) by two, so this adds no random extra targets. }
            int count = (Engine.StrategicMap.Random(4) >>> 2) + CombatInfo.Radius;
            while (count != 0 && targets.Count != 0)
            {
                // The index is below the count, and the list holds no empty slot.
                other = targets[Engine.StrategicMap.Random(targets.Count)]!;
                for (int j = 0, last = CombatInfo.RepeatCount - 1; j <= last; j++)
                {
                    if (!other.Status.Contains(CombatObjectStatuses.Destroyed))
                    {
                        action = CreateCombatAction(source, target: other, chargeMana: false);
                        source.Combat.ExecuteCombatAction(action);
                    }
                }

                _ = targets.Remove(other);
                count -= 1;
            }
        }

        return true;
    }

    // CombatSpells.pas:693
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject source, CombatObject target, WallSituation wallSituation, AbilityDamageValues values)
    {
        if (wallSituation == WallSituation.None || CombatInfo.Range is SpellCombatInfo.UnlimitedRange or >= WallIgnoredRange)
        {
            DamageTypes protection = target.ProtectionTypes;
            DamageTypes immunity = target.ImmunityTypes;
            DamageTypes damageTypes = CombatInfo.DamageTypes;
            int damage = CombatInfo.Damage;
            int defense = target.GetDefense();
            if (wallSituation == WallSituation.Target && ((DamageTypes.Magic | DamageTypes.Death | DamageTypes.Holy) & CombatInfo.DamageTypes) == DamageTypes.None)
            {
                defense += AbilityRules.WallCover;
            }

            int hitPoints = target.HitPoints;
            int resistance = target.GetResistance();
            int damageValue = AbilityRules.StatisticsToLimitedDamageValue(CombatInfo.Attack, damage, damageTypes, maximum: hitPoints, defense, resistance, immunityTypes: immunity, protectionTypes: protection);
            damageValue *= CombatInfo.RepeatCount;
            if (CombatInfo.Radius > 1)
            {
                damageValue = (damageValue * CombatInfo.Radius) >>> 1;
            }

            int maximumDamage = AbilityRules.StatisticsToMaxDamage(damage, damageTypes, immunityTypes: protection, protectionTypes: immunity);
            if (damageValue != 0 && CombatInfo.Radius > 1)
            {
                Battle combat = source.Combat;
                int count = 0;
                int distance = combat.RoundDistance;
                if (CombatInfo.Range == SpellCombatInfo.UnlimitedRange)
                {
                    distance += UnlimitedSpellDistanceBonus;
                }
                else
                {
                    if (CombatInfo.Range >= LongSpellRange)
                    {
                        distance += LongSpellDistanceBonus;
                    }
                    else
                    {
                        if (CombatInfo.Range >= MediumSpellRange)
                        {
                            distance += MediumSpellDistanceBonus;
                        }
                    }
                }

                for (int i = combat.Sides[(int)target.Side].Count - 1; i >= 0; i--)
                {
                    CombatSideIndex side = target.Side;
                    CombatObject? other = combat.Sides[(int)side][i];
                    if (target != other && other.IsEnabled && other.Position >>> 4 == target.Position >>> 4 && other.FastBattleRoundDistance() <= distance && (damageTypes & ~other.ImmunityTypes) != DamageTypes.None)
                    {
                        count += 1;
                    }
                }

                if (count != 0)
                {
                    if (CombatInfo.Radius < count)
                    {
                        count = CombatInfo.Radius;
                    }

                    damageValue += Round(damageValue * count * 0.5);
                }
            }

            return new AbilityDamageValues(
                SourceDamage: damageValue,
                SourceCost: maximumDamage * CombatInfo.RepeatCount,
                TargetDamage: 0,
                TargetCost: 0,
                DamageTypes: damageTypes);
        }
        else
        {
            return default;
        }
    }
}

// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

namespace Aow.Game.Magic.Abilities;

// (melee round)
public class StrikeAbility : AdjustableAbility
{

    // AoWAb.PAS:1210
    public StrikeAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Strike)
    {
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.AttackItem;
        AbilityType = AbilityType.Combat;
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_strikeText);
        _meleeRound = new MeleeRound(this);
    }

    // Every estimate of the ability uses this round, so an estimate allocates none. The ability outlives each
    // battle and each world, and the round keeps no unit after an estimate.
    private readonly MeleeRound _meleeRound;

    // The two values of the round that was calculated last. The round forgets its pair here.
    private (int AttackerDamage, int DefenderDamage) TakeDamageValues()
    {
        (int AttackerDamage, int DefenderDamage) values = (_meleeRound.GetAttackerDamageValue(), _meleeRound.GetDefenderDamageValue());
        _meleeRound.Reset();
        return values;
    }

    /// <summary>The damage value of one strike that nothing answers.</summary>
    internal int GetFreeSwingDamageValue(Troop attacker, Troop defender)
    {
        _meleeRound.CalculateFreeUnitSwing(attacker, defender);
        return TakeDamageValues().AttackerDamage;
    }

    // AoWAb.PAS:1349
    public override CombatMode GetCombatMode(AbilityOwner? owner) => CombatMode.Melee;

    // AoWAb.PAS:1226
    public override AbilityControlTypes GetControlType(AbilityOwner owner) => AbilityControlTypes.None;

    // AoWAb.PAS:1445
    public override void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
        AbilityDamageValues values = default;
        for (int i = 0, last = commands.TargetSide.Count - 1; i <= last; i++)
        {
            CombatObject target = commands.TargetSide[i];
            if (target.IsEnabled && FastBattleValidRoundDistance(commands.Source, target) && CanExecuteMelee(commands.Source, target))
            {
                values = FastBattleGetDamageValues(commands.Source, defender: target, wallSituation: WallSituation.None, damageValues: values);
                if (values.SourceDamage != 0)
                {
                    FastBattleCommand command = new(AbilityId)
                    {
                        Target = target,
                        SourceDamageValue = values.SourceDamage,
                        TargetDamageValue = values.TargetDamage,
                        ExpectedDamageValue = AbilityRules.DamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: values.TargetDamage, commands.Source, target),
                        // { Both original branches assign the same move cost. }
                        MoveCost = values.TargetDamage == 0 ? 2 : 2
                    };

                    commands.Add(command);
                }
            }
        }
    }

    // AoWAb.PAS:1399
    public override bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command)
    {
        // The prefetch that made the command set its target.
        CombatObject target = command.Target!;
        MeleeRound round = new(this);
        round.Calculate(source, defender: target);
        bool isStopped = false;
        int strikeIndex = 0;
        if (source is FastBattleUnit fastUnit)
        {
            fastUnit.State |= FastBattleUnitStates.Vulnerable;
            if (source.FastBattleBehindWall() && source.FastBattleWallInBetween(target.Position) && !target.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing))
            {
                MoveWallCombatAction moveCombatAction = new(null) { Holder = CreationHolder(), CombatObjectId = source.Id, InsideWall = 0 };
                source.Combat.ExecuteCombatAction(moveCombatAction);
            }
        }

        while (strikeIndex < round.Count && !isStopped)
        {
            CombatAction? action = round.CreateStrikeCombatAction(strikeIndex);
            if (action is not null)
            {
                source.Combat.ExecuteCombatAction(action);
                MeleeRound.Strike strike = round[strikeIndex];
                switch (strike.Side)
                {
                    case CombatSideIndex.Attacker:
                        isStopped = !target.IsEnabled;
                        break;
                    case CombatSideIndex.Defender:
                        isStopped = !source.IsEnabled;
                        break;
                    case CombatSideIndex.Neutral:
                    default:
                        break;
                }
            }

            strikeIndex += 1;
        }

        bool result = round.Count != 0;
        return result;
    }

    // AoWAb.PAS:1297
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        if (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying))
        {
            _meleeRound.CalculateUnit(attacker, defender);
            return TakeDamageValues().AttackerDamage;
        }
        else
        {
            return 0;
        }
    }

    // AoWAb.PAS:1308
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)))
        {
            _meleeRound.CalculateUnit(attacker, defender);
            (int attackerDamage, int defenderDamage) = TakeDamageValues();
            DamageTypes immunityTypes = defender.ImmunityTypes;
            return new AbilityDamageValues(
                SourceDamage: attackerDamage,
                SourceCost: 0,
                TargetDamage: defenderDamage,
                TargetCost: 0,
                DamageTypes: _meleeRound.AttackerDamageTypes & ~immunityTypes);
        }
        else
        {
            // { Original leaves the cost fields untouched on this path. }
            return damageValues with
            {
                SourceDamage = 0,
                TargetDamage = 0,
                DamageTypes = DamageTypes.None
            };
        }
    }

    // AoWAb.PAS:1274
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        if (owner is Troop troop)
        {
            int repeats = 2;
            int attack = troop.GetAttack();
            int damage = troop.GetDamage();
            if (troop.GetAbilityEnabled(AbilityId.ExtraStrike))
            {
                repeats += 1;
            }

            return new OffensiveStrength(AbilityRules.LimitedDamage(attack, defense: damage, damage: repeats), DamageTypes: GetDamageTypes(owner));
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:1328
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None && (!defender.GetAbilityEnabled(AbilityId.Flying) || attacker.GetAbilityEnabled(AbilityId.Flying)))
        {
            _meleeRound.Calculate(attacker, defender);
            (int attackerDamage, int defenderDamage) = TakeDamageValues();
            DamageTypes immunityTypes = defender.ImmunityTypes;
            return new AbilityDamageValues(
                SourceDamage: attackerDamage,
                SourceCost: 0,
                TargetDamage: defenderDamage,
                TargetCost: 0,
                DamageTypes: _meleeRound.AttackerDamageTypes & ~immunityTypes);
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:1378
    // The target types stay what the caller passed in.
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
    {
        return owner is Troop troop
            ? info with
            {
                Attack = (sbyte)troop.GetAttack(),
                Damage = (sbyte)troop.GetDamage(),
                DamageTypes = GetDamageTypes(owner),
                RepeatCount = 2
            }
            : info with
            {
                Attack = AbilityCombatInfo.None,
                Damage = AbilityCombatInfo.None,
                DamageTypes = DamageTypes.Physical,
                RepeatCount = 2
            };
    }

    // AoWAb.PAS:1248
    public bool CanExecuteMelee(CombatObject source, CombatObject target)
    {
        bool result = source.Side == CombatSideIndex.Defender
            ? !source.FastBattleBehindWall() || !source.FastBattleWallInBetween(target.Position) || target.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing)
            : !target.FastBattleBehindWall() || !source.FastBattleWallInBetween(target.Position) || source.WallCombatFeatures().Contains(WallCombatFeatures.WallPassing);
        return result && (!target.GetAbilityEnabled(AbilityId.Flying) || source.GetAbilityEnabled(AbilityId.Flying));
    }

    // AoWAb.PAS:1354
    public DamageTypes GetDamageTypes(AbilityOwner owner)
    {
        DamageTypes result;
        if (owner is Troop troop && troop.GetAbilityEnabled(AbilityId.Strike))
        {
            result = DamageTypes.Physical;
            if (troop.GetAbilityEnabled(AbilityId.FireStrike) || troop.GetAbilityEnabled(AbilityId.FireAura))
            {
                result |= DamageTypes.Fire;
            }

            if (troop.GetAbilityEnabled(AbilityId.ColdStrike))
            {
                result |= DamageTypes.Cold;
            }

            if (troop.GetAbilityEnabled(AbilityId.LightningStrike))
            {
                result |= DamageTypes.Lightning;
            }

            if (troop.GetAbilityEnabled(AbilityId.PoisonStrike))
            {
                result |= DamageTypes.Poison;
            }

            if (troop.GetAbilityEnabled(AbilityId.DeathStrike) || troop.GetAbilityEnabled(AbilityId.DarkGift))
            {
                result |= DamageTypes.Death;
            }

            if (troop.GetAbilityEnabled(AbilityId.HolyStrike))
            {
                result |= DamageTypes.Holy;
            }

            if (troop.GetAbilityEnabled(AbilityId.MagicStrike) || troop.GetAbilityEnabled(AbilityId.EnchantedWeapon))
            {
                result |= DamageTypes.Magic;
            }
        }
        else
        {
            return DamageTypes.None;
        }

        return result;
    }

    public override bool Remove(AbilityOwner owner)
    {
        if (!owner.GetOwnAbilityEnabled(AbilityId.Strike))
        {
            return false;
        }

        _ = base.Remove(owner);
        foreach (Ability ability in owner.OwnAbilities.Reversed)
        {
            if (ability is StrikeEnhancementAbility && owner.GetOwnAbilityEnabled(ability.AbilityId))
            {
                while (ability.Remove(owner))
                {
                }
            }
        }

        return true;
    }

    private static readonly string s_strikeText = "Strike";
}

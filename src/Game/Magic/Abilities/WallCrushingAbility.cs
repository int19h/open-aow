// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Rtl;

namespace Aow.Game.Magic.Abilities;

public partial class WallCrushingAbility : TouchAbility
{
    // AoWAb.PAS:1991
    public WallCrushingAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.WallCrushing)
    {
        AbilityType = AbilityType.Combat;
        AbilityName = AbilityRules.TranslateResourceString(GetEngine(), S: s_wallCrushingText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.AttackItem | AbilitySelectionTypes.UseItem;
    }

    // AoWAb.PAS:2076
    public override WallCombatFeatures GetWallCombatFeatures(AbilityOwner owner) => WallCombatFeatures.WallBreaching | WallCombatFeatures.Participate;

    // AoWAb.PAS:2000
    public override int GetDamageValue(Troop attacker, Troop defender)
    {
        int hitPoints = defender.GetHitPoints();
        int defense = defender.GetDefense();
        int resistance = defender.GetResistance();
        DamageTypes immunityTypes = defender.GetImmunityTypes();
        DamageTypes protectionTypes = defender.GetProtectionTypes();
        // AoWAb.PAS:2002. AoWEPACK.dpl 0x55768614 holds 0x0101 (Fire | Wall).
        return AbilityRules.StatisticsToLimitedDamageValue(6, damage: 6, damageTypes: DamageTypes.Fire | DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes);
    }

    // AoWAb.PAS:2006
    public override AbilityDamageValues GetDamageValues(Troop attacker, Troop defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (wallSituation == WallSituation.None)
        {
            // { Original leaves DamageTypes untouched on this successful path. }
            int hitPoints = defender.GetHitPoints();
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.GetImmunityTypes();
            DamageTypes protectionTypes = defender.GetProtectionTypes();
            return damageValues with
            {
                SourceDamage = AbilityRules.StatisticsToLimitedDamageValue(6, damage: 6, damageTypes: DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes),
                SourceCost = AbilityRules.StatisticsToMaxDamage(protectionTypes: defender.GetProtectionTypes(), immunityTypes: defender.GetImmunityTypes(), damage: 6, damageTypes: DamageTypes.Wall),
                TargetDamage = 0,
                TargetCost = 0
            };
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2096
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
        => owner is Troop troop ? new OffensiveStrength(AbilityRules.LimitedDamage(troop.GetAttack(), defense: 6, damage: 1), DamageTypes: DamageTypes.Wall) : strength;

    // AoWAb.PAS:2027
    public override AbilityDamageValues FastBattleGetDamageValues(CombatObject attacker, CombatObject defender, WallSituation wallSituation, AbilityDamageValues damageValues)
    {
        if (CanTouch(attacker, target: defender))
        {
            int hitPoints = defender.HitPoints;
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.GetImmunityTypes();
            DamageTypes protectionTypes = defender.GetProtectionTypes();
            return damageValues with
            {
                SourceDamage = AbilityRules.StatisticsToLimitedDamageValue(6, damage: 6, damageTypes: DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes),
                SourceCost = AbilityRules.StatisticsToMaxDamage(protectionTypes: defender.GetProtectionTypes(), immunityTypes: defender.GetImmunityTypes(), damage: 6, damageTypes: DamageTypes.Wall),
                TargetDamage = 0,
                TargetCost = 0
            };
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2047
    public override AbilityDamageValues TacticalBattleGetDamageValues(CombatObject attacker, CombatObject defender, AbilityDamageValues damageValues)
    {
        if (CanTouch(attacker, target: defender))
        {
            int hitPoints = defender.HitPoints;
            int defense = defender.GetDefense();
            int resistance = defender.GetResistance();
            DamageTypes immunityTypes = defender.GetImmunityTypes();
            DamageTypes protectionTypes = defender.GetProtectionTypes();
            return damageValues with
            {
                SourceDamage = AbilityRules.StatisticsToLimitedDamageValue(6, damage: 6, damageTypes: DamageTypes.Wall, maximum: hitPoints, defense, resistance, immunityTypes, protectionTypes),
                SourceCost = AbilityRules.StatisticsToMaxDamage(protectionTypes: defender.GetProtectionTypes(), immunityTypes: defender.GetImmunityTypes(), damage: 6, damageTypes: DamageTypes.Wall),
                TargetDamage = 0,
                TargetCost = 0
            };
        }
        else
        {
            return default;
        }
    }

    // AoWAb.PAS:2067
    public override AbilityCombatInfo GetCombatInfo(AbilityOwner? owner, AbilityCombatInfo info)
        => new(TargetTypes: CombatTargetTypes.None, Attack: 6, Damage: 6, DamageTypes: DamageTypes.Wall, RepeatCount: 1);

    // AoWAb.PAS:2105
    public override bool CanTouch(CombatObject source, CombatObject target)
    {
        bool result = base.CanTouch(source, target);
        return result && target is not CombatUnit;
    }

    private static readonly string s_wallCrushingText = "Wall Crushing";

    private static DamageCombatAction CreateDamageCombatAction(CombatObject source, CombatObject target, int attack, int damage, DamageTypes damageTypes)
    {
        DamageCombatAction damageCombatAction = new(null);
        return RefCountedInitialization.Run(damageCombatAction, initialize: () =>
        {
            damageCombatAction.Holder = source;
            damageCombatAction.Generate(source, target, attack: attack.TruncateToSByte(), damage: damage.TruncateToSByte(), damageTypes);
        });
    }
}

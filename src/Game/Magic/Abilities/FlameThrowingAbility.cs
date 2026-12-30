// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;

using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public class FlameThrowingAbility : BreathAbility
{
    // AoWAb.PAS:4934
    [SetsRequiredMembers]
    public FlameThrowingAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.FlameThrowing)
    {
        BattleView = new()
        {
            BattleEffect = BattleEffectType.Breath,
            RangedPathKind = RangedPathKind.TargetOnly,
            CombatTargetEvaluation = CombatTargetEvaluation.Breath,
            RangedImpactKind = RangedImpactKind.Breath,
            StrikeReach = StrikeTargets.Units | StrikeTargets.Structures | StrikeTargets.Terrain,
        };
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_flameThrowingText);
        AttackRangedAttack = 4;
        DamageRangedAttack = 3;
        DamageTypesRangedAttack = DamageTypes.Fire;
    }

    // AoWAb.PAS:4943
    public override OffensiveStrength GetOffensiveStrength(AbilityOwner? owner, OffensiveStrength strength)
    {
        int attackRepeatRangedAttack = GetAttackRepeatRangedAttack(owner);
        int damageRangedAttack = GetDamageRangedAttack(owner);
        int damage = AbilityRules.LimitedDamage(GetAttackRangedAttack(owner), defense: damageRangedAttack, damage: attackRepeatRangedAttack);
        return new OffensiveStrength(damage * 2, DamageTypes: GetDamageTypesRangedAttack(owner));
    }

    private static readonly string s_flameThrowingText = "Flame Throwing";
}

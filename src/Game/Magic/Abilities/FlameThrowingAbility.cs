// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public class FlameThrowingAbility : BreathAbility
{
    public override BattleEffectType BattleEffect => BattleEffectType.Breath;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.Breath;
    public override RangedImpactKind RangedImpactKind => RangedImpactKind.Breath;

    // AoWAb.PAS:4934
    public FlameThrowingAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.FlameThrowing)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_flameThrowingText);
        AttackRangedAttack = 4;
        DamageRangedAttack = 3;
        DamageTypesRangedAttack = DamageTypes.Fire;
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.Structures | StrikeTargets.Terrain;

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

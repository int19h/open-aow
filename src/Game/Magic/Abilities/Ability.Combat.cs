using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public partial class Ability
{
    public virtual BattleEffectType BattleEffect => BattleEffectType.None;
    public virtual RangedPathKind RangedPathKind => CombatKindDefaults.RangedPathKind;
    public virtual bool ShotHitsWalls => false;
    public virtual bool ScaleCombatDamage => CombatKindDefaults.ScaleCombatDamage;
    public virtual bool IgnoreOwnDamage => false;
    public virtual int AIValueFactorWithoutMelee => CombatKindDefaults.AIValueFactorWithoutMelee;
    public virtual CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.None;
    public virtual RangedImpactKind RangedImpactKind => RangedImpactKind.None;
    public virtual RangedTargetMode RangedTargetMode => RangedTargetMode.Keep;
    public virtual int RangedFrameStep => CombatKindDefaults.RangedFrameStep;
    public virtual bool PlayEffectStartSound => false;
    public virtual TouchMoveKind TouchMoveKind => TouchMoveKind.Default;
    public virtual bool AllowsEmptyTouchTarget => false;
    public virtual bool PreventsFlee => false;
}

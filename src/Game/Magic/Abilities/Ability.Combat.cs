using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public partial class Ability
{
    public virtual BattleEffectType BattleEffect => BattleEffectType.None;
    public virtual RangedPathKind RangedPathKind => RangedPathKind.Arc50;
    public virtual bool CanTargetWalls => false;
    public virtual bool ScaleCombatDamage => true;
    public virtual bool IgnoreOwnDamage => false;
    public virtual int AIValueWithoutMelee => 1;
    public virtual CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.None;
    public virtual RangedImpactKind RangedImpactKind => RangedImpactKind.None;
    public virtual RangedTargetMode RangedTargetMode => RangedTargetMode.Keep;
    public virtual int RangedFrameStep => 1;
    public virtual bool PlayEffectStartSound => false;
    public virtual TouchMoveKind TouchMoveKind => TouchMoveKind.Default;
    public virtual bool AllowsEmptyTouchTarget => false;
    public virtual bool PreventsFlee => false;
}

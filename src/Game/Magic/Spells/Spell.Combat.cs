using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

public partial class Spell
{
    public virtual BattleEffectType BattleEffect => BattleEffectType.None;
    public virtual RangedPathKind RangedPathKind => CombatKindDefaults.RangedPathKind;
    public virtual bool ShotHitsWalls => false;
    public virtual RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Path;
    public virtual bool ScaleCombatDamage => CombatKindDefaults.ScaleCombatDamage;
    public virtual bool ScaleCombatHexDamage => CombatKindDefaults.ScaleCombatHexDamage;
    public virtual bool ReverseAllTargetDamage => false;
    public virtual int? AICombatRange => null;
    public virtual CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.None;
    public virtual int ScreenStrikeCount => CombatKindDefaults.ScreenStrikeCount;
    public virtual ScreenTarget ScreenTarget => CombatKindDefaults.ScreenTarget;
    public virtual RangedEventKind RangedEventKind => RangedEventKind.Default;
    public virtual RangedImpactKind RangedImpactKind => RangedImpactKind.None;
    public virtual RangedTargetMode RangedTargetMode => RangedTargetMode.Keep;
    public virtual int RangedFrameStep => CombatKindDefaults.RangedFrameStep;
    public virtual bool PlayEffectStartSound => false;
    public virtual bool PlayActionCastSound => CombatKindDefaults.PlayActionCastSound;
    public virtual BattleParticleStyle BattleParticleStyle => BattleParticleStyle.Default;
}

using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

public partial class Spell
{
    public virtual BattleEffectType BattleEffect => BattleEffectType.None;
    public virtual RangedPathKind RangedPathKind => RangedPathKind.Arc50;
    public virtual bool CanTargetWalls => false;
    public virtual RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Path;
    public virtual bool ScaleCombatDamage => true;
    public virtual bool ScaleCombatHexDamage => true;
    public virtual bool ReverseAllTargetDamage => false;
    public virtual int? AICombatRange => null;
    public virtual CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.None;
    public virtual int ScreenStrikeCount => 35;
    public virtual int ScreenTargetHexCount => 7;
    public virtual ScreenTargetKind ScreenTargetKind => ScreenTargetKind.Units;
    public virtual RangedEventKind RangedEventKind => RangedEventKind.Default;
    public virtual RangedImpactKind RangedImpactKind => RangedImpactKind.None;
    public virtual RangedTargetMode RangedTargetMode => RangedTargetMode.Keep;
    public virtual int RangedFrameStep => 1;
    public virtual bool PlayEffectStartSound => false;
    public virtual bool PlayActionCastSound => true;
    public virtual BattleParticleStyle BattleParticleStyle => BattleParticleStyle.Default;
}

using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public sealed record AbilityBattleView
{
    public static AbilityBattleView Default { get; } = new();

    public BattleEffectType BattleEffect { get; init; } = BattleEffectType.None;
    public RangedPathKind RangedPathKind { get; init; } = RangedPathKind.Arc50;
    public bool ShotHitsWalls { get; init; }
    public CombatTargetEvaluation CombatTargetEvaluation { get; init; } = CombatTargetEvaluation.None;
    public RangedImpactKind RangedImpactKind { get; init; } = RangedImpactKind.None;
    public RangedTargetMode RangedTargetMode { get; init; } = RangedTargetMode.Keep;
    public int RangedFrameStep { get; init; } = CombatKindDefaults.RangedFrameStep;
    public StrikeTargets StrikeReach { get; init; } = StrikeTargets.None;
    public bool PreventsFlee { get; init; }

    public override int GetHashCode() => throw new NotSupportedException("AbilityBattleView does not support identity hashing on the game thread (issue 417).");
}

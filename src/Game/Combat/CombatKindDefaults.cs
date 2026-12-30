namespace Aow.Game.Combat;

public readonly record struct ScreenTarget(int HexCount, ScreenTargetKind Kind);

public static class CombatKindDefaults
{
    public const RangedPathKind RangedPathKind = RangedPathKind.Arc50;
    public const bool ScaleCombatDamage = true;
    public const bool ScaleCombatHexDamage = true;
    public const int ScreenStrikeCount = 35;
    public const int RangedFrameStep = 1;
    public const int AIValueFactorWithoutMelee = 1;
    public const bool PlayActionCastSound = true;

    public static ScreenTarget ScreenTarget { get; } = new(HexCount: 7, Kind: ScreenTargetKind.Units);
}

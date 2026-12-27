// Translated from AoWE.pas.
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public readonly record struct AbilityCombatInfo(CombatTargetTypes TargetTypes, sbyte Attack, sbyte Damage, DamageTypes DamageTypes, sbyte RepeatCount)
{
    /// <summary>The <see cref="Attack"/>, <see cref="Damage"/> or <see cref="RepeatCount"/> of an ability that has none.</summary>
    internal const sbyte None = -1;
}

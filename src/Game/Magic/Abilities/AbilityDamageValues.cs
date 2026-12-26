// Translated from AoWE.pas.
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

/// <summary>The value of an attack for the computer player: what it does to the target and what it costs the source.</summary>
public readonly record struct AbilityDamageValues(int SourceDamage, int SourceCost, int TargetDamage, int TargetCost, DamageTypes DamageTypes);

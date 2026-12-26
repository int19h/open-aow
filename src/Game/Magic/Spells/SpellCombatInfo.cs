// Translated from AoWE.pas.
using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

public readonly record struct SpellCombatInfo(sbyte Attack, sbyte Damage, DamageTypes DamageTypes, sbyte RepeatCount, sbyte Range, sbyte Radius, CombatTargetTypes TargetTypes)
{
    /// <summary>The <see cref="Range"/> of a spell that reaches every place of the battle.</summary>
    internal const sbyte UnlimitedRange = -1;
}

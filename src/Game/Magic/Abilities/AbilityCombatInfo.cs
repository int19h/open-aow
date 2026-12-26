// Translated from AoWE.pas.
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

// Each set keeps the width of its Delphi set: a value is cut to that width when it is assigned.
public struct AbilityCombatInfo
{
    /// <summary>The <see cref="Attack"/>, <see cref="Damage"/> or <see cref="RepeatCount"/> of an ability that has none.</summary>
    internal const sbyte None = -1;

    public CombatTargetTypes TargetTypes { get; set; }

    public sbyte Attack { get; internal set; }
    public sbyte Damage { get; internal set; }

    public DamageTypes DamageTypes { get; set; }

    public sbyte RepeatCount { get; internal set; }
}

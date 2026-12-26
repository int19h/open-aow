// Translated from AoWE.pas.
using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

// Each set keeps the width of its Delphi set: a value is cut to that width when it is assigned.
public struct SpellCombatInfo
{
    /// <summary>The <see cref="Range"/> of a spell that reaches every place of the battle.</summary>
    internal const sbyte UnlimitedRange = -1;

    public sbyte Attack { get; internal set; }
    public sbyte Damage { get; internal set; }

    public DamageTypes DamageTypes { get; set; }

    public sbyte RepeatCount { get; internal set; }
    public sbyte Range { get; internal set; }
    public sbyte Radius { get; internal set; }

    public CombatTargetTypes TargetTypes { get; set; }
}

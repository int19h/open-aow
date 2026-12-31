// Translated from AoWE.pas.
namespace Aow.Game.Units;

/// <summary>A set of <see cref="UnitType"/> values: bit n is the member of ordinal n, as in the stored Delphi set.</summary>
[Flags, FlagsOf(typeof(UnitType))]
public enum UnitTypes : byte
{
    None = 0,
    Humanoid = 1 << 0,
    Creature = 1 << 1,
    Machine = 1 << 2,
}

/// <summary>The conversions between a single <see cref="UnitType"/> and its flag in <see cref="UnitTypes"/>.</summary>
public static class UnitTypeConversions
{
    extension(UnitType value)
    {
        /// <summary>The flag of the value. A value outside the members' ordinals has no flag, as it is in no Delphi set.</summary>
        public UnitTypes ToFlag() => value is >= UnitType.Humanoid and <= UnitType.Machine ? (UnitTypes)(1U << (int)value) : UnitTypes.None;

        /// <summary>A being with a body, alive or undead, and not a thing that somebody built.</summary>
        internal bool IsBeing => value is UnitType.Humanoid or UnitType.Creature;
    }
}

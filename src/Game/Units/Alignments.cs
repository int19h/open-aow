// Translated from AoWE.pas.
namespace Aow.Game.Units;

/// <summary>A set of <see cref="Alignment"/> values: bit n is the member of ordinal n, as in the stored Delphi set.</summary>
[Flags, FlagsOf(typeof(Alignment))]
public enum Alignments : byte
{
    None = 0,
    PureGood = 1 << 0,
    Good = 1 << 1,
    PureNeutral = 1 << 2,
    Neutral = 1 << 3,
    Evil = 1 << 4,
    PureEvil = 1 << 5,
    Unaligned = 1 << 6,
}

/// <summary>The flag of an <see cref="Alignment"/> in <see cref="Alignments"/>, and the side that it takes.</summary>
public static class AlignmentConversions
{
    extension(Alignment value)
    {
        /// <summary>The flag of the value. A value outside the members' ordinals has no flag, as it is in no Delphi set.</summary>
        public Alignments ToFlag() => value is >= Alignment.PureGood and <= Alignment.Unaligned ? (Alignments)(1U << (int)value) : Alignments.None;

        /// <summary>The good side: pure good and good.</summary>
        internal bool IsGood => value is Alignment.PureGood or Alignment.Good;

        /// <summary>The evil side: evil and pure evil.</summary>
        internal bool IsEvil => value is Alignment.Evil or Alignment.PureEvil;
    }
}

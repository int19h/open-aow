// Translated from AoWE.pas.
namespace Aow.Game.Session;

/// <summary>A set of <see cref="DiplomaticRelation"/> values: bit n is the member of ordinal n, as in the stored Delphi set.</summary>
[Flags, FlagsOf(typeof(DiplomaticRelation))]
public enum DiplomaticRelations : byte
{
    None = 0,
    Peace = 1 << 0,
    War = 1 << 1,
    Alliance = 1 << 2,
    Unknown = 1 << 3,
}

/// <summary>The conversions between a single <see cref="DiplomaticRelation"/> and its flag in <see cref="DiplomaticRelations"/>.</summary>
public static class DiplomaticRelationConversions
{
    extension(DiplomaticRelation relation)
    {
        /// <summary>The flag of the relation. A value outside the members' ordinals has no flag, as it is in no Delphi set.</summary>
        public DiplomaticRelations ToFlag() => relation is >= DiplomaticRelation.Peace and <= DiplomaticRelation.Unknown ? (DiplomaticRelations)(1U << (int)relation) : DiplomaticRelations.None;
    }
}

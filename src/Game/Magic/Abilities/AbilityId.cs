using System.Globalization;
using Aow.Engine;

namespace Aow.Game.Magic.Abilities;

public readonly partial record struct AbilityId(int Value) : IOptionalOriginalId<AbilityId>, IComparable<AbilityId>
{
    public int Index => Value;
    public int OriginalValue => Value;
    public static int NoneValue => -1;
    int IOriginalValue.NoneValue => NoneValue;

    /// <summary>The census stores ability absence as 65535. A present 65535 collides and loads as null through OptionalId. Required Id refuses that stored value.</summary>
    public static int? StoredUInt16None => 65_535;

    public static AbilityId FromInt32(int value) => new(value);
    /// <summary>Reads the integer message form. Stored forms go through <see cref="PersistSupport"/>.</summary>
    public static AbilityId? FromOriginal(int value) => value == NoneValue ? null : FromInt32(value);
    public int CompareTo(AbilityId other) => Value.CompareTo(other.Value);
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}

public static class AbilityIdExtensions
{
    // The last ability the original game numbered. Dark Gift is the ability that carries this number.
    internal const int LastOriginalAbility = AbilityId.Values.DarkGift;

    public static int ToOriginal(this AbilityId? ability) => ability?.Value ?? AbilityId.NoneValue;
}

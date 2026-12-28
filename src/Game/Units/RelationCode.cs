namespace Aow.Game.Units;

/// <summary>
/// The numbers of an independent relation that name no race. The relation of an independent army, group or city is the
/// number of its race when all its units belong to one race, and one of these codes when they do not. Each code but
/// <see cref="None"/> stands for an alignment, so the codes are values and not a missing value. Saves hold the numbers.
/// </summary>
public static class RelationCode
{
    /// <summary>No relation: the owner is a player, or the units are unaligned. The rules read it as neutral.</summary>
    public const int None = -1;

    /// <summary>Good units of several races.</summary>
    public const int Good = -2;

    /// <summary>Neutral or mixed units of several races.</summary>
    public const int Neutral = -3;

    /// <summary>Evil units of several races.</summary>
    public const int Evil = -4;
}

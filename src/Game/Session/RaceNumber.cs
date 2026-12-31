namespace Aow.Game.Session;

/// <summary>
/// The number form of a race. In memory no race is null. Files, and the picture numbers that the original computes
/// from a race, hold <see cref="None"/> for it.
/// </summary>
internal static class RaceNumber
{
    /// <summary>The number of the original for no race.</summary>
    public const int None = -1;

    /// <summary>The place of the halflings in the lists of race names, shields and colors.</summary>
    public const int Halfling = 5;

    /// <summary>The place of the undead in the lists of race names, shields and colors. It is the last of the twelve races.</summary>
    public const int Undead = 11;

    /// <summary>The place of the independents in the lists of race names, shields and colors, after the twelve races.</summary>
    public const int Independents = 12;

    public static int? FromOriginal(int race) => race == None ? null : race;

    public static int ToOriginal(int? race) => race ?? None;
}

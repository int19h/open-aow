namespace Aow.Game.Session;

/// <summary>
/// What the type of a player changes in the rules, one row for each type. The rules ask the row, so a new computer
/// player is one more row. The numbers of the enum are no order of strength, because the king and the emperor follow
/// the independents.
/// </summary>
internal sealed record PlayerTypeRules
{
    /// <summary>One of the five computer players. The independents are none, although the computer moves them.</summary>
    public required bool IsComputerPlayer { get; init; }

    /// <summary>
    /// The lord, the king and the emperor. Their groups split off a defense or search again when a plan ends
    /// (BehaviorAG.pas:256). They prefer peace with a computer player to peace with a human (AI.pas:347), and an offer
    /// of peace depends on the races (AI.pas:408).
    /// </summary>
    public required bool IsAdvanced { get; init; }

    /// <summary>How often a turn runs through the plans. Null keeps the number that the control has. AI.pas:187.</summary>
    public required int? ProcessCyclesMax { get; init; }

    /// <summary>How many targets a group grades before it decides. AIGroup.pas:3229.</summary>
    public required int ValidTargetLimit { get; init; }

    /// <summary>A defending group measures the way to a target by a search of the map. AGCPlugins.pas:238.</summary>
    public required bool SearchesMovePathToDefend { get; init; }

    /// <summary>The gold income is multiplied by the factor, and then the bonus is added. Player.PAS:607.</summary>
    public required double IncomeFactor { get; init; }

    public required int IncomeBonus { get; init; }

    /// <summary>The mana that one point of power gives. Spells.PAS:2209.</summary>
    public required double ManaConversionFactor { get; init; }

    /// <summary>The experience that a hero gets each day, above the number for the level. Hero.PAS:1283.</summary>
    public required int DailyExperienceBonus { get; init; }

    /// <summary>The gold, and again the mana, above the amount of the map at the start. AoWHSMap.PAS:2593.</summary>
    public required int StartBonus { get; init; }

    /// <summary>The type that an easy campaign puts in the place of this one. Null keeps the type. Diplomacy.pas:2370.</summary>
    public PlayerType? EasierType { get; init; }

    /// <summary>The type that a hard campaign puts in the place of this one. Null keeps the type. Diplomacy.pas:2376.</summary>
    public PlayerType? HarderType { get; init; }

    private static readonly PlayerTypeRules s_human = new()
    {
        IsComputerPlayer = false,
        IsAdvanced = false,
        ProcessCyclesMax = null,
        ValidTargetLimit = 5,
        SearchesMovePathToDefend = false,
        IncomeFactor = 1,
        IncomeBonus = 0,
        ManaConversionFactor = 1,
        DailyExperienceBonus = 0,
        StartBonus = 0,
    };

    private static readonly PlayerTypeRules s_independent = s_human with { ProcessCyclesMax = 3 };

    private static readonly PlayerTypeRules s_warrior = s_human with
    {
        IsComputerPlayer = true,
        ProcessCyclesMax = 5,
        HarderType = PlayerType.Cpu3,
    };

    private static readonly PlayerTypeRules s_knight = new()
    {
        IsComputerPlayer = true,
        IsAdvanced = false,
        ProcessCyclesMax = 7,
        ValidTargetLimit = 7,
        SearchesMovePathToDefend = true,
        IncomeFactor = 1,
        IncomeBonus = 0,
        ManaConversionFactor = 1.25,
        DailyExperienceBonus = 1,
        StartBonus = 0,
        EasierType = PlayerType.Cpu1,
        HarderType = PlayerType.Cpu4,
    };

    private static readonly PlayerTypeRules s_lord = new()
    {
        IsComputerPlayer = true,
        IsAdvanced = true,
        ProcessCyclesMax = 9,
        ValidTargetLimit = 10,
        SearchesMovePathToDefend = true,
        IncomeFactor = 2,
        IncomeBonus = 0,
        ManaConversionFactor = 1.5,
        DailyExperienceBonus = 2,
        StartBonus = 0,
        EasierType = PlayerType.Cpu2,
        HarderType = PlayerType.Cpu5,
    };

    private static readonly PlayerTypeRules s_king = s_lord with
    {
        IncomeFactor = 2.5,
        IncomeBonus = 50,
        ManaConversionFactor = 1.75,
        DailyExperienceBonus = 3,
        StartBonus = 250,
        EasierType = PlayerType.Cpu3,
        HarderType = PlayerType.Cpu5,
    };

    private static readonly PlayerTypeRules s_emperor = s_lord with
    {
        IncomeFactor = 3,
        IncomeBonus = 100,
        ManaConversionFactor = 2,
        DailyExperienceBonus = 4,
        StartBonus = 500,
        EasierType = PlayerType.Cpu3,
        HarderType = null,
    };

    public override int GetHashCode() => throw new NotSupportedException("PlayerTypeRules does not support identity hashing on the game thread (issue 417).");

    /// <summary>The row of the type. A number that is no type, from a damaged file, gets the row of a human.</summary>
    public static PlayerTypeRules Of(PlayerType playerType) => playerType switch
    {
        PlayerType.Cpu1 => s_warrior,
        PlayerType.Cpu2 => s_knight,
        PlayerType.Cpu3 => s_lord,
        PlayerType.Cpu4 => s_king,
        PlayerType.Cpu5 => s_emperor,
        PlayerType.Independent => s_independent,
        PlayerType.Human or PlayerType.Free or _ => s_human,
    };
}

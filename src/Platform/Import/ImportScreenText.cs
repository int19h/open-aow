namespace Aow.Platform.Import;

/// <summary>The words of the screen that asks for the game files, the same on every phone.</summary>
public static class ImportScreenText
{
    public const string Title = "Add the game files";

    public const string TitleAgain = "Add the game files again";

    public const string DamagedLead = "The game files on this device are damaged or incomplete. Your saved games are kept.";

    public const string Incomplete = "The copy of the game is not complete.";

    public const string DamagedCopy = "This copy of the game is damaged. Download or copy it again.";

    public const string FailedStartEnding = "Open OpenAoW again to add the game files again. Your saved games are kept.";

    public const string Explanation =
        """
        OpenAoW plays the original game and needs its files. Choose one of these:

        •  the Windows installer from GOG, setup_age_of_wonders_….exe
        •  a zip file of an installed game

        OpenAoW unpacks the file into its own storage. You can delete the file afterwards.
        """;

    public const string Choose = "Choose File…";

    public static string TitleFor(MobileStart mode) => mode == MobileStart.ImportAfterDamage ? TitleAgain : Title;

    public static string ExplanationFor(MobileStart mode, string? refusal = null)
    {
        return mode == MobileStart.ImportAfterDamage
            ? DamagedLead + "\n\n" + Explanation
            : mode == MobileStart.ImportIncomplete ? (refusal ?? Incomplete) + "\n\n" + Explanation : Explanation;
    }

    public static string FailedStartMessage() => "The Age of Wonders game files cannot be read.\n\n" + FailedStartEnding;

    public static string Failure(Exception error) => error is GameImportException ? error.Message : $"The import failed.\n\n{error.Message}";
}

/// <summary>What the phone does after it asks whether the game can start.</summary>
public enum MobileStart
{
    Play,
    Import,
    ImportAfterDamage,
    ImportIncomplete,
    ImportDamaged,
}

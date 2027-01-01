using Aow.Rtl.Localize;

namespace Aow.Platform;

/// <summary>
/// The sentences that the hosts show when the game starts or stops (docs/specs/deviations.md section 361). A start that fails
/// before the settings are read shows them in English.
/// </summary>
[PortTexts]
internal static class HostText
{
    internal const string Stopped = "OpenAoW stopped.";
    internal const string LogFolder = "The log is in this folder:";
    internal const string FoldersNotCreated = "The game folders cannot be created in %0:s.";
    internal const string NotStarted = "The game did not start.";
    internal const string FilesCanBeAddedAgain = "The game files can be added again at the next start if they are the cause.";
    internal const string NextStartOffersFiles = "The next start offers to add the game files again.";
    internal const string GameFilesNotRead = "The Age of Wonders game files cannot be read.";
    internal const string OpenAgain = "Open OpenAoW again to add the game files again. Your saved games are kept.";
    internal const string FileNotRead = "The file was not read.";
    internal const string SettingsUnread = "The settings file %0:s cannot be read. The game starts with its standard settings and does not write over the file. Changes of the settings are not kept this time.";
    internal const string SettingsUnreadClosed = "The settings file cannot be read. The game starts with the standard settings, and changes of the settings are not kept this time.";
    internal const string SettingsRefused = "The settings file %0:s is damaged. The game goes on without it. A copy of the damaged file is at %1:s.";
    internal const string SettingsRefusedClosed = "The settings file was damaged. The game starts with the standard settings.";
    internal const string FoldersNotCreatedClosed = "The game folders cannot be created. The game cannot start.";
    internal const string StoppedClosed = "OpenAoW stopped. Start the game again.";
    internal const string GameFilesDamagedClosed = "The game files are damaged or incomplete.";
    internal const string ImportFailed = "The import failed. The game files were not added.";

    // A list of file names. The first value is the names before the last one, with commas between them.
    internal const string FileList = "%0:s and %1:s";
    internal const string GameFilesDamaged = "The game files are damaged or incomplete: %0:s.";
    internal const string PictureFileDamaged = "The game file %0:s is damaged. Its pictures are missing.";
    internal const string PictureFilesDamaged = "The game files %0:s are damaged. Their pictures are missing.";
    internal const string TextFileDamaged = "The game file %0:s is damaged. Its texts are missing.";
    internal const string TextFilesDamaged = "The game files %0:s are damaged. Their texts are missing.";
    internal const string PlayerFileDamaged = "The file %0:s in the player folder is damaged.";
    internal const string PlayerFilesDamaged = "The files %0:s in the player folder are damaged.";
    internal const string OtherFileDamaged = "The game file %0:s is damaged.";
    internal const string OtherFilesDamaged = "The game files %0:s are damaged.";
}

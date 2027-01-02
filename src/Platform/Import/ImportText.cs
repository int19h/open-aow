using Aow.Rtl.Localize;

namespace Aow.Platform.Import;

/// <summary>
/// The sentences of the screen that asks for the game files. They come before the game files exist, so their translations are
/// the ones that the port ships.
/// </summary>
[PortTexts]
internal static class ImportText
{
    internal const string Title = "Add the game files";
    internal const string TitleAgain = "Add the game files again";
    internal const string DamagedLead = "The game files on this device are damaged or incomplete. Your saved games are kept.";
    internal const string NeedsGameFiles = "OpenAoW plays the original game and needs its files. Choose one of these:";
    internal const string WindowsInstaller = "the Windows installer from GOG, setup_age_of_wonders_….exe";
    internal const string ZipFile = "a zip file of an installed game";
    internal const string InstalledFolder = "the folder of an installed game";
    internal const string FileCanGo = "OpenAoW unpacks the file into its own storage. You can delete the file afterwards.";
    internal const string Choose = "Choose File…";

    // The desktop also takes a folder, which the phones do not.
    internal const string FolderStays = "OpenAoW uses a folder where it is and never writes to it.";
    internal const string ChooseFolder = "Choose Folder…";
    internal const string TryAgain = "Try Again";
    internal const string Cancel = "Cancel";
    internal const string NoDialog = "The system cannot show its window for choosing files. Start OpenAoW with --game-root and the folder of the game.";

    // The refusals of an import. The log has the English sentence.
    internal const string Incomplete = "The copy of the game is not complete.";
    internal const string DamagedCopy = "This copy of the game is damaged. Download or copy it again.";
    internal const string DamagedFile = "The file is damaged or not complete. Download or copy it again.";
    internal const string CannotBeWritten = "The game files cannot be written. The device needs about 400 MB of free space.";
    internal const string UnknownFile = "This file is neither GOG's Age of Wonders installer nor a zip file.";
    internal const string UnknownProgram = "This program is not the Age of Wonders installer from GOG.";
    internal const string UnknownInstallerFormat = "This installer has a format that OpenAoW does not read (%0:s). Install the game on a computer, pack its folder into a zip file and choose that file.";
    internal const string ZipWithoutGame = "This zip file holds no installed Age of Wonders. Pack the whole game folder, the one with the folders Release, Images and Scenario.";
    internal const string FolderIsGone = "The folder with the game files is not there: %0:s. Connect its drive and try again, or choose the game files again.";
    internal const string FolderWithoutGame = "This folder holds no installed Age of Wonders. Choose the whole game folder, the one with the folders Release, Images and Scenario.";
    internal const string SeveralGames = "This folder holds more than one Age of Wonders. Choose the folder of one of them.";
    internal const string IncompleteFolder = "This copy of the game is not complete. Missing: %0:s.";
    internal const string FolderOfPlayer = "The folder of the game and the folder with your saved games have to be separate: %0:s.";
    internal const string ImportRuns = "Another OpenAoW unpacks the game files at this moment.";
    internal const string StartsAfterImport = "This one starts when they are ready.";
    internal const string FilesInUse = "Another OpenAoW plays with the game files. Close it and choose the file again.";
    internal const string NotUnpacked = "OpenAoW cannot unpack the game files.";
    internal const string NotOpened = "%0:s does not open this file.";
    internal const string Failed = "The import failed.";
}

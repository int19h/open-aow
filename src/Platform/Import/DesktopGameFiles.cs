using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Platform.Import;

/// <summary>
/// Finds the game files at a start on a desktop, in the order of docs/specs/platform.md section 7, and keeps the folder that
/// the player chose. The checks are those of the phones (<see cref="GameDataImporter"/>).
/// </summary>
public sealed class DesktopGameFiles
{
    /// <summary>The switch that asks for the game files again.</summary>
    public const string ChooseSwitch = "--choose-game";

    // Beside the folder of the player and not in it, because the game keeps the two layers of its files apart.
    private const string ImportSuffix = "-GameData";

    private const int LockAttempts = 5;
    private const int LockPauseMilliseconds = 100;

    private static readonly DesktopStart.Ask s_wait = new(MobileStart.Import, IsWaiting: true);

    private readonly string _userDirectory;
    private readonly InstalledGames _installedGames;

    internal DesktopGameFiles(string userDirectory, InstalledGames installedGames)
    {
        _userDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(userDirectory));
        _installedGames = installedGames;
        Settings = new JsonSettingsStore(_userDirectory);
    }

    /// <summary>Where an installer or a zip file is unpacked.</summary>
    internal string ImportFolder => _userDirectory + ImportSuffix;

    /// <summary>The settings of the player. The game reads them again when it starts.</summary>
    internal JsonSettingsStore Settings { get; }

    private string? ChosenFolder
    {
        get => Settings.Read(JsonSettingsStore.GameFolderKey) is string { Length: > 0 } folder ? folder : null;
        set
        {
            if (value != ChosenFolder)
            {
                Settings.Write(JsonSettingsStore.GameFolderKey, value ?? "");
            }
        }
    }

    /// <summary>The game files for a start of the program, or null when the player closed the screen.</summary>
    /// <param name="gameRoot">The value of --game-root.</param>
    /// <param name="chooses">Whether --choose-game asks for the screen.</param>
    /// <param name="userDirectory">The folder with the saves and the settings.</param>
    /// <param name="frameLimit">The number of pictures after which the screen ends, 0 for no limit.</param>
    /// <exception cref="ArgumentException">No place is known and the system has no display for the screen.</exception>
    public static DesktopStart.Play? Find(string? gameRoot, bool chooses, string userDirectory, int frameLimit)
        => Find(gameRoot, environmentRoot: ConfiguredPaths.ConfiguredGameRoot, chooses: chooses, userDirectory: userDirectory, installedGames: InstalledGames.OfThisComputer,
            show: (files, ask) => DesktopImportScreen.Run(files, ask, frameLimit));

    internal static DesktopStart.Play? Find(string? gameRoot, string? environmentRoot, bool chooses, string userDirectory, Func<InstalledGames> installedGames, Func<DesktopGameFiles, DesktopStart.Ask, DesktopStart.Play?> show)
    {
        if (gameRoot is not null && chooses)
        {
            throw new ArgumentException($"Choose one of --game-root and {ChooseSwitch}.");
        }

        // A named place is taken as it is. Its error ends the start and no other copy takes its place.
        if (gameRoot is not null || (environmentRoot is not null && !chooses))
        {
            return new(gameRoot is { Length: > 0 } ? gameRoot : environmentRoot ?? throw new ArgumentException(ConfiguredPaths.MissingGameRootOptionMessage), userDirectory, IsImported: false);
        }

        DesktopGameFiles files = new(userDirectory, installedGames: installedGames());
        ISettingsStore? settings = RtlHost.Settings;
        try
        {
            // The sentences have the language of the settings, or the one of the device before the first choice.
            ImportScreenText.LoadTexts();
            RtlHost.Settings = files.Settings;
            return (chooses ? new DesktopStart.Ask(MobileStart.Import) : files.Next()) switch
            {
                DesktopStart.Play play => play,
                DesktopStart.Ask ask => show(files, arg2: files.WithDamagedSettings(ask)),
                _ => null,
            };
        }
        finally
        {
            // The host of the game reads the settings again.
            RtlHost.Settings = settings;
        }
    }

    /// <summary>The chosen folder, then the unpacked files, then an installed copy, then the screen.</summary>
    internal DesktopStart Next() => ChosenFolder is { } chosen ? NextChosen(chosen) : NextUnpacked(takesInstalled: true);

    /// <summary>The unpacked files, then an installed copy, then the screen. While another process unpacks files, the screen waits for it.</summary>
    /// <param name="takesInstalled">Whether an installed copy serves too.</param>
    internal DesktopStart NextUnpacked(bool takesInstalled)
    {
        MobileStart next = MobileStart.Import;
        if (HasUnpackedFiles())
        {
            // A look can put the files of an import that ended early back, so none runs meanwhile. Games that play from the files
            // share them, and then there is nothing to put back.
            using FolderLock? folderLock = TakeAlone().Lock ?? FolderLock.TryTake(ImportFolder, isShared: true);
            if (folderLock is null)
            {
                return s_wait;
            }

            next = GameDataImporter.Next(ImportFolder, playerFolder: _userDirectory);
        }

        return next switch
        {
            MobileStart.Play => PlayUnpacked(),
            MobileStart.ImportAfterDamage => new DesktopStart.Ask(next),
            MobileStart.Import or MobileStart.ImportIncomplete or MobileStart.ImportDamaged or _ => (takesInstalled ? FindInstalled() : null) ?? (DesktopStart)new DesktopStart.Ask(next, Message: next == MobileStart.ImportIncomplete ? Refusal(ImportFolder)?.PlayerMessage : null),
        };
    }

    /// <summary>Plays from a folder that the player chose, and keeps it for the next starts.</summary>
    /// <exception cref="GameImportException">The folder does not serve. The message says why.</exception>
    internal DesktopStart.Play UseFolder(string folder)
    {
        string root = GameFolder.Find(folder);
        if (Refusal(root) is { } refusal)
        {
            throw refusal;
        }

        ChosenFolder = root;
        return Play(root, source: "chosen by the player", isImported: false);
    }

    /// <summary>
    /// Unpacks an installer or a zip file and plays from it. A folder that the player chose before is then forgotten. While
    /// another process unpacks files, the start waits for those.
    /// </summary>
    /// <exception cref="GameImportException">The file does not serve. The message says why.</exception>
    internal DesktopStart Import(string file, IProgress<GameImportProgress> progress, CancellationToken cancellation)
    {
        (FolderLock? alone, bool isImporting) = TakeAlone();
        using (alone)
        {
            if (alone is null)
            {
                return isImporting ? s_wait : throw new GameImportException(ImportText.FilesInUse);
            }

            using FileStream source = File.OpenRead(file);
            try
            {
                GameDataImporter.Import(source, folder: ImportFolder, progress: progress, cancellation: cancellation);
            }
            catch (GameImportException error) when (error.Message.StartsWith(ImportText.CannotBeWritten, comparisonType: StringComparison.Ordinal) && error.InnerException is { } cause && SystemFailures.Of(cause) != SystemFailure.NoSpace)
            {
                // The sentence of the phones names the free space. Here another cause gets its own reason.
                throw new GameImportException(ImportText.NotUnpacked, innerException: cause, showsReason: true);
            }
        }

        ChosenFolder = null;
        return PlayUnpacked();
    }

    private bool HasUnpackedFiles()
        => Directory.Exists(ImportFolder) || File.Exists(ImportFolder + FolderLock.Suffix) || Directory.Exists(ImportFolder + GameDataImporter.ReplacedSuffix);

    // The look of another start lasts a moment, and an import lasts longer. An import that ends meanwhile starts its game, and then
    // its files serve this process too.
    private (FolderLock? Lock, bool IsImporting) TakeAlone()
    {
        bool isImporting = false;
        for (int i = 0; i < LockAttempts; i++)
        {
            if (FolderLock.TryTake(ImportFolder, isShared: false) is { } alone)
            {
                return (alone, isImporting);
            }

            using (FolderLock? shared = FolderLock.TryTake(ImportFolder, isShared: true))
            {
                isImporting |= shared is null;
            }

            Thread.Sleep(LockPauseMilliseconds);
        }

        return (null, isImporting);
    }

    private DesktopStart PlayUnpacked()
        => FolderLock.TryTake(ImportFolder, isShared: true) is { } shared ? Play(ImportFolder, source: "unpacked by OpenAoW", isImported: true) with { Lock = shared } : s_wait;

    // A choice replaces a damaged settings file before the game reads it, so the screen tells the player about the copy of that file.
    private DesktopStart.Ask WithDamagedSettings(DesktopStart.Ask ask)
        => Settings.TakeRefusedFile() is not (var file, var copy) ? ask
            : ask with { Place = ask.Place ?? file, Message = PlayerFiles.Sentence(HostText.SettingsRefused, closed: HostText.SettingsRefusedClosed, paths: [file, copy], isLogged: true) + (ask.Message is null ? "" : $"\n\n{ask.Message}") };

    private DesktopStart NextChosen(string folder)
    {
        if (!Directory.Exists(folder))
        {
            HostLog.Warning(RtlHost.Logger, text: $"The chosen game folder is not there: {folder}");
            return new DesktopStart.Ask(MobileStart.Import, Message: ImportScreenText.FolderIsGone(folder), CanTryAgain: true, Place: folder);
        }

        if (Refusal(folder) is not { } refusal)
        {
            return Play(folder, source: "chosen by the player", isImported: false);
        }

        HostLog.Warning(RtlHost.Logger, text: $"The chosen game folder does not serve: {folder}. {refusal.Message}");
        return new DesktopStart.Ask(MobileStart.Import, Message: $"{refusal.PlayerMessage}\n\n{folder}", CanTryAgain: true, Place: folder);
    }

    private DesktopStart.Play? FindInstalled()
    {
        foreach (InstalledGame game in _installedGames.Find())
        {
            string folder = GameFolder.WithoutLink(game.Folder);
            if (Refusal(folder) is not { } refusal)
            {
                return Play(folder, source: $"named by {game.Source}", isImported: false);
            }

            HostLog.Information(RtlHost.Logger, text: $"The game folder named by {game.Source} does not serve: {folder}. {refusal.Message}");
        }

        return null;
    }

    // Why a start does not take the folder, or null when it does. The game never writes to a folder that is apart from the player's.
    private GameImportException? Refusal(string root)
        => LayeredFileSystem.AreSeparate(root, _userDirectory) ? GameFolder.Refusal(root) : new GameImportException(ImportText.FolderOfPlayer, value: _userDirectory);

    private DesktopStart.Play Play(string folder, string source, bool isImported)
    {
        HostLog.Information(RtlHost.Logger, text: $"Game files, {source}: {folder}");
        return new(folder, _userDirectory, IsImported: isImported);
    }
}

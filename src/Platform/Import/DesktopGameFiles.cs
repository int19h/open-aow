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
    internal DesktopStart Next()
    {
        if (ChosenFolder is { } chosen)
        {
            return NextChosen(chosen);
        }

        MobileStart next = GameDataImporter.Next(ImportFolder, playerFolder: _userDirectory);
        return next switch
        {
            MobileStart.Play => Play(ImportFolder, source: "unpacked by OpenAoW", isImported: true),
            MobileStart.ImportAfterDamage => new DesktopStart.Ask(next),
            MobileStart.Import or MobileStart.ImportIncomplete or MobileStart.ImportDamaged or _ => FindInstalled() ?? (DesktopStart)new DesktopStart.Ask(next, Message: next == MobileStart.ImportIncomplete ? Refusal(ImportFolder)?.PlayerMessage : null),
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

    /// <summary>Unpacks an installer or a zip file and plays from it. A folder that the player chose before is then forgotten.</summary>
    /// <exception cref="GameImportException">The file does not serve. The message says why.</exception>
    internal DesktopStart.Play Import(string file, IProgress<GameImportProgress> progress, CancellationToken cancellation)
    {
        using (FileStream source = File.OpenRead(file))
        {
            GameDataImporter.Import(source, folder: ImportFolder, progress: progress, cancellation: cancellation);
        }

        ChosenFolder = null;
        return Play(ImportFolder, source: "unpacked by OpenAoW", isImported: true);
    }

    // A choice replaces a damaged settings file before the game reads it, so the screen tells the player about the copy of that file.
    private DesktopStart.Ask WithDamagedSettings(DesktopStart.Ask ask)
        => Settings.TakeRefusedFile() is not (var file, var copy) ? ask
            : ask with { Message = PlayerFiles.Sentence(HostText.SettingsRefused, closed: HostText.SettingsRefusedClosed, paths: [file, copy], isLogged: true) + (ask.Message is null ? "" : $"\n\n{ask.Message}") };

    private DesktopStart NextChosen(string folder)
    {
        if (!Directory.Exists(folder))
        {
            HostLog.Warning(RtlHost.Logger, text: $"The chosen game folder is not there: {folder}");
            return new DesktopStart.Ask(MobileStart.Import, Message: ImportScreenText.FolderIsGone(folder), CanTryAgain: true);
        }

        if (Refusal(folder) is not { } refusal)
        {
            return Play(folder, source: "chosen by the player", isImported: false);
        }

        HostLog.Warning(RtlHost.Logger, text: $"The chosen game folder does not serve: {folder}. {refusal.Message}");
        return new DesktopStart.Ask(MobileStart.Import, Message: $"{refusal.PlayerMessage}\n\n{folder}", CanTryAgain: true);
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

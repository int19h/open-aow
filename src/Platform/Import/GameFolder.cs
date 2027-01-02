namespace Aow.Platform.Import;

/// <summary>The game in a folder that is used where it is. Everything here reads, and nothing writes to the folder or beside it.</summary>
internal static class GameFolder
{
    private const int LevelsAbove = 3;
    private const int LevelsBelow = 2;
    private const int NamedFiles = 3;

    private static readonly EnumerationOptions s_readable = new() { IgnoreInaccessible = true };

    /// <summary>
    /// The game folder for the folder that a player chose: that folder, one above it, or the only one below it. A folder above
    /// serves for a player who chose Release or Scenario, and one below for a player who chose the folder of a store.
    /// </summary>
    /// <exception cref="GameImportException">No such folder holds the game, or more than one below it does.</exception>
    public static string Find(string chosenFolder)
    {
        string chosen = Path.TrimEndingDirectorySeparator(Path.GetFullPath(chosenFolder));
        return WithoutLink(AtOrAbove(chosen) ?? Below(chosen) ?? throw new GameImportException(ImportText.FolderWithoutGame));
    }

    /// <summary>The folder behind a link, because the file system of the game takes no link as its root.</summary>
    public static string WithoutLink(string folder)
    {
        string game = Path.TrimEndingDirectorySeparator(folder);
        try
        {
            return new DirectoryInfo(game).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? game;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return game;
        }
    }

    /// <summary>Why the game in <paramref name="folder"/> does not start, with the names of missing files, or null when it starts.</summary>
    public static GameImportException? Refusal(string folder)
    {
        if (GameDataImporter.CanStart(folder))
        {
            return null;
        }

        IReadOnlyList<string> missing = GameContent.Missing(folder);
        return missing.Count == 0
            ? new GameImportException(GameDataImporter.LastRefusal ?? ImportText.DamagedCopy)
            : new GameImportException(ImportText.IncompleteFolder, value: string.Join(", ", values: missing.Take(NamedFiles)) + (missing.Count > NamedFiles ? ", …" : ""));
    }

    private static string? AtOrAbove(string chosen)
    {
        // A folder with a part of the game is the one that the player means, and the message then names what is missing.
        if (GameDataImporter.HoldsGame(chosen) || GameContent.Missing(chosen).Count < GameContent.Required.Count)
        {
            return chosen;
        }

        string? folder = Path.GetDirectoryName(chosen);
        for (int i = 0; i < LevelsAbove && folder is not null; i++)
        {
            if (GameDataImporter.HoldsGame(folder))
            {
                return folder;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    private static string? Below(string chosen)
    {
        string[] level = [chosen];
        for (int i = 0; i < LevelsBelow; i++)
        {
            level = [.. level.SelectMany(Folders)];
            string[] games = [.. level.Where(GameDataImporter.HoldsGame)];
            if (games.Length != 0)
            {
                return games.Length == 1 ? games[0] : throw new GameImportException(ImportText.SeveralGames);
            }
        }

        return null;
    }

    private static IEnumerable<string> Folders(string folder)
        => Directory.Exists(folder) ? Directory.EnumerateDirectories(folder, searchPattern: "*", enumerationOptions: s_readable) : [];
}

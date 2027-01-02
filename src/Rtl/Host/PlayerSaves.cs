namespace Aow.Rtl.Host;

/// <summary>
/// The one rule for a save the player deletes. The file is the player's own file in
/// <see cref="IFileSystem.SaveFolder"/>, and the companion beside it ends with <see cref="CompanionSuffix"/>.
/// An installed file of the same name stays. A link out of the player's folder is refused.
/// </summary>
public static class PlayerSaves
{
    /// <summary>The companion of a save, beside the save, with the hash of its content.</summary>
    public const string CompanionSuffix = ".seat.json";

    /// <summary>True when <paramref name="path"/> is a file the player owns in the save folder.</summary>
    public static bool CanDelete(IFileSystem files, string path)
    {
        if (files.SaveFolder is not { Length: > 0 } folder || !files.FileExists(path) || files.DirectoryExists(path))
        {
            return false;
        }

        if (files.Layer(path) is not ("user" or "single"))
        {
            return false;
        }

        string? parent = Parent(path);
        return parent is not null && PhysicalFileSystem.SamePath(files, first: parent, second: folder);
    }

    /// <summary>
    /// Deletes the player's copy of <paramref name="path"/> and then its companion. A file that is already gone is
    /// deleted. A missing folder, a link and a file outside the save folder are refused, and the companion stays
    /// when the save itself is refused. Once the save is gone, a companion that stays is a line in the log and the
    /// delete has succeeded.
    /// </summary>
    public static void Delete(IFileSystem files, string path)
    {
        string? folder = files.SaveFolder;
        string? parent = Parent(path);
        if (folder is not { Length: > 0 } || parent is null || !PhysicalFileSystem.SamePath(files, first: parent, second: folder))
        {
            throw new UnauthorizedAccessException(path);
        }

        if (files.DirectoryExists(path) || files.Layer(path) is "root" or "input")
        {
            throw new UnauthorizedAccessException(path);
        }

        files.DeleteOwnCopy(path);
        string companion = path + CompanionSuffix;
        if (!CanDelete(files, path: companion))
        {
            return;
        }

        try
        {
            files.DeleteOwnCopy(companion);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    private static string? Parent(string path)
    {
        int cut = path.LastIndexOfAny(['\\', '/']);
        return cut <= 0 ? null : path[..cut].TrimEnd('\\', '/');
    }
}

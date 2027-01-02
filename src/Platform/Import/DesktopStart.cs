namespace Aow.Platform.Import;

/// <summary>What the desktop does at a start: it plays from a folder, or it asks the player for the game files.</summary>
public abstract record DesktopStart
{
    private DesktopStart()
    {
    }

    // GetHashCode throws so a hash of this record cannot take an identity hash of its Type
    // through EqualityContract on the game thread (issue 417). Equals stays.
    public override int GetHashCode()
        => throw new NotSupportedException("DesktopStart does not support identity hashing on the game thread (issue 417).");

    /// <summary>The game starts with the files in <paramref name="Folder"/>.</summary>
    /// <param name="Folder">The game root.</param>
    /// <param name="UserDirectory">The folder with the saves and the settings.</param>
    /// <param name="IsImported">Whether OpenAoW unpacked the files itself. It never writes to another folder.</param>
    public sealed record Play(string Folder, string UserDirectory, bool IsImported) : DesktopStart
    {
        /// <summary>Keeps an import of another process away from unpacked files. It stays until this process ends.</summary>
        internal FolderLock? Lock { get; init; }

        /// <summary>The save or the map that the player opened with the game while the screen for the game files was there.</summary>
        public string? OpenedFile { get; init; }
    }

    /// <summary>The screen asks the player.</summary>
    /// <param name="Mode">What the title and the explanation say.</param>
    /// <param name="Message">Why the files of an earlier start do not serve, for the player.</param>
    /// <param name="CanTryAgain">Whether the same place can come back, such as a drive that is not connected.</param>
    /// <param name="IsWaiting">Whether another process unpacks the game files, and this start goes on when it has finished.</param>
    /// <param name="Place">The folder or the file that the message is about.</param>
    public sealed record Ask(MobileStart Mode, string? Message = null, bool CanTryAgain = false, bool IsWaiting = false, string? Place = null) : DesktopStart;
}

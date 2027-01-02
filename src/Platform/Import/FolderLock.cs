using Aow.Rtl;

namespace Aow.Platform.Import;

/// <summary>
/// The right of one process to the unpacked game files, over all processes of the computer. An import has the files alone. Games
/// that play from them share them. The lock is an open file beside the folder, so the system ends it with its process.
/// </summary>
internal sealed class FolderLock : IDisposable
{
    public const string Suffix = ".lock";

    private const int SharingViolation = unchecked((int)0x8007_0020);
    private const int WouldBlockOnLinux = 11;
    private const int WouldBlockOnApple = 35;

    private readonly FileStream? _file;

    private FolderLock(FileStream? file) => _file = file;

    /// <summary>The lock, or null while another process has one that does not go with it.</summary>
    /// <param name="folder">The folder of the unpacked files. It does not have to exist.</param>
    /// <param name="isShared">Whether other processes can share the folder.</param>
    public static FolderLock? TryTake(string folder, bool isShared)
    {
        string path = folder + Suffix;
        try
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return new(new FileStream(path, mode: FileMode.OpenOrCreate, access: isShared ? FileAccess.Read : FileAccess.ReadWrite, share: isShared ? FileShare.Read : FileShare.None));
        }
        catch (IOException error) when (error.HResult is SharingViolation or WouldBlockOnLinux or WouldBlockOnApple)
        {
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A place without locks is no reason to stop. The import itself says what it cannot write.
            HostLog.Warning(RtlHost.Logger, text: $"The game files have no lock: {error.Message}");
            return new(file: null);
        }
    }

    public void Dispose() => _file?.Dispose();
}

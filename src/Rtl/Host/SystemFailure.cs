using System.Security;

namespace Aow.Rtl.Host;

/// <summary>Why the system did not read or write a file. None is an error that does not come from the system.</summary>
public enum SystemFailure
{
    None,
    NoSpace,
    NoRight,
    NotThere,
    Other,
}

public static class SystemFailures
{
    private const int WindowsHandleDiskFull = unchecked((int)0x8007_0027);
    private const int WindowsDiskFull = unchecked((int)0x8007_0070);

    // .NET puts the number of the system into HResult on Linux, macOS and the phones.
    private const int NoSpaceOnDevice = 28;
    private const int QuotaReachedOnApple = 69;
    private const int QuotaReachedOnLinux = 122;
    private const int ReadOnlyStorage = 30;

    // HResult of an IOException that a program made without a number of the system.
    private const int NoNumber = unchecked((int)0x8013_1620);

    /// <summary>
    /// The kind of <paramref name="error"/>. The message of a system error has the path in it. An error that the game itself
    /// makes has its own reason in the message, so it is <see cref="SystemFailure.None"/>.
    /// </summary>
    public static SystemFailure Of(Exception error) => error switch
    {
        UnauthorizedAccessException or SecurityException => SystemFailure.NoRight,
        FileNotFoundException or DirectoryNotFoundException or DriveNotFoundException => SystemFailure.NotThere,
        PathTooLongException => SystemFailure.Other,
        EndOfStreamException => SystemFailure.None,
        IOException { HResult: NoSpaceOnDevice or QuotaReachedOnApple or QuotaReachedOnLinux or WindowsDiskFull or WindowsHandleDiskFull } => SystemFailure.NoSpace,
        IOException { HResult: ReadOnlyStorage } => SystemFailure.NoRight,
        IOException { HResult: not NoNumber } => SystemFailure.Other,
        _ => SystemFailure.None,
    };
}

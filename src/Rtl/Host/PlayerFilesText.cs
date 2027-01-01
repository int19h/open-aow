using Aow.Rtl.Localize;

namespace Aow.Rtl.Host;

/// <summary>What a phone says in place of a message of the system, because that message has a path in it.</summary>
[PortTexts]
public static class PlayerFilesText
{
    public const string NoSpace = "The device has no free space.";
    public const string NoRight = "The system does not let the game use the file.";
    public const string NotThere = "The file is not there.";
    public const string NotReadOrWritten = "A file cannot be read or written.";
}

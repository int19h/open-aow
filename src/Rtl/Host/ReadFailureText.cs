using Aow.Rtl.Localize;

namespace Aow.Rtl.Host;

/// <summary>The sentences a load shows when the detail would be a path. The desktop sentences stay in the diagnostic.</summary>
[PortTexts]
public static class ReadFailureText
{
    public const string SaveNotRead = "The game files are damaged or incomplete. The save was not read.";
    public const string ProgramFailed = "The program failed to read the file.";
    public const string FileNotDecoded = "The file cannot be decoded.";
    public const string FileLeftUnread = "The file is damaged or incomplete and was not read.";
}

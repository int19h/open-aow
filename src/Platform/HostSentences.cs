using Aow.Rtl.Localize;

namespace Aow.Platform;

/// <summary>What a phone shows when the game stops or cannot make its folders. The reason is the message of the error, in English.</summary>
public static class HostSentences
{
    /// <param name="logFolder">The folder of the log, for a host whose player can open it.</param>
    public static string Stopped(Exception error, string? logFolder = null)
    {
        string text = $"{PortMessage.Translate(HostText.Stopped)}\n\n{error.Message}";
        return logFolder is null ? text : $"{text}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{logFolder}";
    }

    public static string FoldersNotCreated(string folder, Exception error)
        => $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [folder])}\n\n{error.Message}";
}

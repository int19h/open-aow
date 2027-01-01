using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Platform;

/// <summary>What a phone shows when the game stops or cannot make its folders. The reason is the message of the error, in English.</summary>
public static class HostSentences
{
    /// <param name="logFolder">The folder of the log, for a host whose player can open it.</param>
    public static string Stopped(Exception error, string? logFolder = null)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            string text = $"{PortMessage.Translate(HostText.Stopped)}\n\n{error.Message}";
            return logFolder is null ? text : $"{text}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{logFolder}";
        }

        string reason = RtlHost.PlayerReason(error.Message);
        string shown = reason.Length == 0
            ? PortMessage.Translate(HostText.StoppedClosed)
            : $"{PortMessage.Translate(HostText.Stopped)}\n\n{reason}";
        if (logFolder is null)
        {
            return shown;
        }

        string folder = RtlHost.PlayerPath(logFolder);
        return folder.Length == 0 ? shown : $"{shown}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{folder}";
    }

    public static string FoldersNotCreated(string folder, Exception error)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            return $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [folder])}\n\n{error.Message}";
        }

        string reason = RtlHost.PlayerReason(error.Message);
        string shown = RtlHost.PlayerPath(folder);
        string text = shown.Length == 0
            ? PortMessage.Translate(HostText.FoldersNotCreatedClosed)
            : PortMessage.Format(HostText.FoldersNotCreated, arguments: [shown]);
        return reason.Length == 0 ? text : $"{text}\n\n{reason}";
    }
}

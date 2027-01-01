using Aow.Game.Text;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Platform;

/// <summary>The two error texts that the phones and the desktop share.</summary>
public static class HostSentences
{
    /// <summary>The caller writes the error to the log.</summary>
    /// <param name="error">The error that ended the game.</param>
    /// <param name="logFolder">The folder of the log, for a host whose player can open it.</param>
    public static string Stopped(Exception error, string? logFolder = null)
    {
        string text = $"{PortMessage.Translate(HostText.Stopped)}\n\n{FileErrorText.Reason(error)}";
        return logFolder is null || !RtlHost.PlayerSeesFiles ? text : $"{text}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{logFolder}";
    }

    /// <summary>No log file is open yet when the folders are made, so this writes what a phone leaves out.</summary>
    public static string FoldersNotCreated(string folder, Exception error)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            return $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [folder])}\n\n{error.Message}";
        }

        PlayerFiles.NoteLeftOut($"{PortMessage.FormatEnglish(HostText.FoldersNotCreated, arguments: [folder])} {error.Message}");
        string text = PortMessage.Translate(HostText.FoldersNotCreatedClosed), reason = PlayerFiles.Reason(error, other: "");
        return reason.Length == 0 ? text : $"{text}\n\n{reason}";
    }
}

using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aow.Rtl.Host;

/// <summary>
/// What a message for the player says about a file. A player who can open the folders of the game reads the full path. A
/// phone names a file as the Files app shows it, from the folder of the game on, and names a file in a closed folder by its
/// file name alone. The log gets what a message leaves out.
/// </summary>
public static class PlayerFiles
{
    // An iPhone has two names for its folders: /var and /private/var.
    private const string ApplePrivate = "/private";

    /// <summary>The name of a file in a message. It is never empty for a path that has a name.</summary>
    /// <param name="path">A path of the computer.</param>
    public static string Name(string path)
    {
        string shown = ShownName(path);
        if (shown != path)
        {
            NoteLeftOut($"A message for the player names {shown}. The path is {path}.");
        }

        return shown;
    }

    /// <summary><see cref="Name"/> of the host path of <paramref name="path"/>, which is a path of the game.</summary>
    public static string HostName(string path) => Name(RtlHost.Files.HostPath(path));

    /// <summary><see cref="Name"/> without a line in the log, for a caller that has written the path there.</summary>
    public static string ShownName(string path)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            return path;
        }

        string inside = Inside(path);
        return inside.Length == 0 ? Leaf(path) : inside;
    }

    /// <summary>
    /// The sentence <paramref name="text"/> with its paths. On a phone it is <paramref name="closed"/>, a sentence without
    /// a path, when one of them is not inside the folder of the player.
    /// </summary>
    /// <param name="text">A text of the port with a place for each path.</param>
    /// <param name="closed">A text of the port without a path.</param>
    /// <param name="paths">Paths of the computer.</param>
    /// <param name="isLogged">Whether the caller has written the paths to the log.</param>
    public static string Sentence(string text, string closed, string[] paths, bool isLogged = false)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            return PortMessage.Format(text, arguments: Arguments(paths));
        }

        if (!isLogged)
        {
            NoteLeftOut(PortMessage.FormatEnglish(text, arguments: Arguments(paths)));
        }

        string[] inside = [.. paths.Select(Inside)];
        return inside.Contains("") ? PortMessage.Translate(closed) : PortMessage.Format(text, arguments: Arguments(inside));
    }

    /// <summary>
    /// Why something failed. A phone shows the kind of a system error and not its message. The caller writes the error to the
    /// log, because this does not.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="other">The text for a system error of no known kind. It is empty when the sentence in front of it says enough.</param>
    public static string Reason(Exception error, string other = PlayerFilesText.NotReadOrWritten)
        => RtlHost.PlayerSeesFiles ? error.Message
            : SystemFailures.Of(error) is not SystemFailure.None and var failure ? Reason(failure, other: other)
            : WithoutFolders(error.Message);

    /// <summary>The sentence for a kind of system error on a phone.</summary>
    public static string Reason(SystemFailure failure, string other)
    {
        string text = failure switch
        {
            SystemFailure.NoSpace => PlayerFilesText.NoSpace,
            SystemFailure.NoRight => PlayerFilesText.NoRight,
            SystemFailure.NotThere => PlayerFilesText.NotThere,
            SystemFailure.None or SystemFailure.Other or _ => other,
        };
        return text.Length == 0 ? "" : PortMessage.Translate(text);
    }

    /// <summary>
    /// A finished text on a phone. Each full path of a known folder goes, and what stands behind it stays. Nothing else is a
    /// path here: a slash also stands in TCP/IP, in a date and in a fraction.
    /// </summary>
    /// <param name="text">A text that is finished, so that the paths in it are not known as values.</param>
    /// <param name="file">The path of the file that the text is about, when it is known.</param>
    public static string WithoutFolders(string text, string? file = null)
    {
        if (RtlHost.PlayerSeesFiles)
        {
            return text;
        }

        foreach (string folder in KnownFolders(file))
        {
            text = WithoutFolder(text, folder: folder);
        }

        return text;
    }

    /// <summary>
    /// Writes what a message leaves out to the log. A start that fails before the log is open writes it to the log of the
    /// system, which takes the error stream of a phone.
    /// </summary>
    public static void NoteLeftOut(string text)
    {
        if (RtlHost.LoggerFactory is NullLoggerFactory)
        {
            Console.Error.WriteLine("OpenAoW: " + text.ReplaceLineEndings(" "));
            return;
        }

        HostLog.Information(RtlHost.Logger, text: text);
    }

    // The folder of the player first, because a closed folder can hold it. Then the closed folders, the inner ones first.
    private static IEnumerable<string> KnownFolders(string? file)
    {
        IFileSystem files = RtlHost.Files;
        List<string> folders = [.. RtlHost.ClosedFolders.OrderByDescending(static folder => folder.Length)];
        if (files.UserDirectory is { Length: > 0 } player)
        {
            folders.Insert(0, item: player);
        }

        if (!OperatingSystem.IsWindows())
        {
            // The drive that the paths of the game have there.
            folders.Add(files.VirtualDrive);
        }

        if (file is not null && Path.IsPathRooted(file))
        {
            folders.Add(file[..^Leaf(file).Length]);
        }

        return folders.Select(Flat).Where(static folder => folder.Length > 1);
    }

    private static string WithoutFolder(string text, string folder)
    {
        int start = 0;
        while (start < text.Length)
        {
            int found = text.Replace('\\', '/').IndexOf(folder, startIndex: start, comparisonType: StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                break;
            }

            int end = found + folder.Length;
            int first = text[..found].EndsWith(ApplePrivate, comparisonType: StringComparison.OrdinalIgnoreCase) ? found - ApplePrivate.Length : found;
            if ((first > 0 && IsNamePart(text[first - 1])) || (end < text.Length && IsNamePart(text[end])))
            {
                // A longer name that only starts or ends with the same letters.
                start = end;
                continue;
            }

            bool hasName = end + 1 < text.Length && text[end] is '\\' or '/' && !IsPathEnd(text[end + 1]);
            string shown = hasName ? RestOfPath(text, start: end + 1) : Leaf(folder);
            int next = hasName ? end + 1 + shown.Length : end;
            text = text[..first] + shown + text[next..];
            start = first + shown.Length;
        }

        return text;
    }

    private static string RestOfPath(string text, int start)
    {
        int end = start;
        while (end < text.Length && !IsPathEnd(text[end]))
        {
            end++;
        }

        return text[start..end].Replace('\\', '/');
    }

    private static bool IsNamePart(char character) => char.IsLetterOrDigit(character) || character is '-' or '_';

    private static bool IsPathEnd(char character) => char.IsWhiteSpace(character) || character is '\'' or '"' or ',' or ';';

    /// <summary>The place of a file from the folder of the player on. It is empty for that folder itself and for every other place.</summary>
    public static string Inside(string path)
    {
        string file = Flat(path), folder = Flat(RtlHost.Files.UserDirectory ?? "");
        return folder.Length > 0 && file.Length > folder.Length && file[folder.Length] == '/'
            && HostNameComparer.OrdinalIgnoreCase.Equals(file[..folder.Length], y: folder)
                ? file[(folder.Length + 1)..]
                : "";
    }

    private static string Flat(string path)
    {
        string flat = path.Replace('\\', '/').TrimEnd('/');
        return flat.StartsWith(ApplePrivate + "/var/", comparisonType: StringComparison.Ordinal) ? flat[ApplePrivate.Length..] : flat;
    }

    private static string Leaf(string path)
    {
        string trimmed = path.TrimEnd('\\', '/');
        return trimmed[(trimmed.LastIndexOfAny(['\\', '/']) + 1)..];
    }

    private static FormatArg[] Arguments(string[] paths) => [.. paths.Select(static path => (FormatArg)path)];
}

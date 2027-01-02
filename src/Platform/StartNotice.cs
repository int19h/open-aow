using System.ComponentModel;
using System.Diagnostics;
using Aow.AppIcon;
using Aow.Rtl;
using Microsoft.Win32.SafeHandles;

namespace Aow.Platform;

/// <summary>What is around the process at its start.</summary>
/// <param name="HasReader">Whether somebody reads the output: a terminal, a file or another program.</param>
/// <param name="HasDisplay">Whether the process can show a window.</param>
internal readonly record struct StartSurroundings(bool HasReader, bool HasDisplay)
{
    /// <summary>Looks around. On Windows this also lets go of a console that opened for this process alone.</summary>
    public static StartSurroundings Take()
        => OperatingSystem.IsWindows()
            ? new(WindowsConsole.KeepsConsole() || WindowsConsole.HasOutput(), HasDisplay: Environment.UserInteractive && !HasHiddenVideo())
            : new(HasUnixReader(), HasDisplay: (OperatingSystem.IsMacOS() || IsSet("DISPLAY") || IsSet("WAYLAND_DISPLAY")) && !HasHiddenVideo());

    private static bool IsSet(string variable) => Environment.GetEnvironmentVariable(variable) is { Length: > 0 };

    // The drivers of SDL for a run that shows nothing.
    private static bool HasHiddenVideo()
        => (Environment.GetEnvironmentVariable("SDL_VIDEO_DRIVER") ?? Environment.GetEnvironmentVariable("SDL_VIDEODRIVER")) is "dummy" or "offscreen";

    // A desktop that starts a program gives it the null device or the journal of the system, which the player does not see.
    // GLib names the process that it started for a desktop entry, whatever it gives it.
    private static bool HasUnixReader()
        => !Console.IsInputRedirected || !Console.IsOutputRedirected || !Console.IsErrorRedirected
            || (Environment.GetEnvironmentVariable("GIO_LAUNCHED_DESKTOP_FILE_PID") != Environment.ProcessId.ToString()
                && (HasUnixReader(1) || HasUnixReader(2)));

    private static bool HasUnixReader(int descriptor)
    {
        try
        {
            using SafeFileHandle handle = new(descriptor, ownsHandle: false);
            return handle.Type != FileHandleType.CharacterDevice && (handle.Type != FileHandleType.Socket || !IsJournal(descriptor));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // The descriptor is closed.
            return false;
        }
    }

    // systemd names the journal by the device and the number of its socket.
    private static bool IsJournal(int descriptor)
        => Environment.GetEnvironmentVariable("JOURNAL_STREAM")?.Split(':') is [_, var number]
            && new FileInfo($"/proc/self/fd/{descriptor}").LinkTarget == $"socket:[{number}]";
}

/// <summary>
/// The one rule for a message of a start (docs/specs/platform.md section 7.2). A start that ends before the window of the game
/// says why. The message goes to the output when somebody reads that, and to a box when nobody does. A run without a player
/// never gets a box, because nobody closes it.
/// </summary>
public sealed class StartNotice
{
    private bool _showsBox;

    internal StartNotice(IReadOnlyList<string> arguments, StartSurroundings surroundings)
    {
        HasPlayer = !IsToolRun(arguments) && !arguments.Contains("--frames") && !arguments.Contains("--help");
        _showsBox = HasPlayer && surroundings is { HasReader: false, HasDisplay: true };
    }

    /// <summary>Whether a player sits in front of this run. A run with --frames and the runs of the tools have none.</summary>
    public bool HasPlayer { get; }

    /// <summary>Call it before anything else writes to the console.</summary>
    /// <param name="arguments">The command line.</param>
    public static StartNotice Take(IReadOnlyList<string> arguments) => new(arguments, surroundings: StartSurroundings.Take());

    /// <summary>Whether the run checks the program and plays no game.</summary>
    /// <param name="arguments">The command line.</param>
    public static bool IsToolRun(IReadOnlyList<string> arguments)
        => arguments.Contains("--fixture") || arguments.Contains("--smoke-test") || arguments.Any(static argument => argument.StartsWith("--verify", comparisonType: StringComparison.Ordinal));

    /// <summary>
    /// Shows the text in a box, or writes it to the error output. A start has one reason to end, so a later text has no box.
    /// </summary>
    /// <param name="text">A finished text for the player.</param>
    public void Tell(string text) => Tell(text, showBox: static text => ShowBox(text, tryShow: HostErrorBox.TryShow, showOfSystem: ShowBoxOfSystem));

    /// <summary>
    /// The outcome of the run is settled, and only the cleaning up is left. An error of that is no message for the player, so it
    /// has no box.
    /// </summary>
    public void End() => _showsBox = false;

    internal void Tell(string text, Action<string> showBox)
    {
        if (!_showsBox)
        {
            Console.Error.WriteLine(text);
            return;
        }

        End();
        HostLog.Information(RtlHost.Logger, text: $"Message: {text}");
        showBox(text);
    }

    /// <summary>Whether a library of the system or of the package did not load.</summary>
    internal static bool IsMissingLibrary(Exception? error)
        => error is not null && (error is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException || IsMissingLibrary(error.InnerException));

    /// <summary>Shows the box of SDL, or the one of the system when SDL is missing or has no place for it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="tryShow">The box of SDL. The result is false when it did not show.</param>
    /// <param name="showOfSystem">The box of the system. It can fail without a word.</param>
    internal static void ShowBox(string text, Func<string, bool> tryShow, Action<string> showOfSystem)
    {
        try
        {
            if (tryShow(text))
            {
                return;
            }
        }
        catch (Exception error) when (IsMissingLibrary(error))
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: nameof(StartNotice));
        }

        // A system without a program for messages shows nothing, and a program that starts can fail too. The journal of the
        // desktop then has the text. It comes first, because a box waits for the player.
        Console.Error.WriteLine(text);
        showOfSystem(text);
    }

    private static void ShowBoxOfSystem(string text)
    {
        if (OperatingSystem.IsWindows())
        {
            WindowsConsole.ShowError(ApplicationIdentity.Name, text: text);
            return;
        }

        foreach ((string name, string[] arguments) in MessagePrograms(text))
        {
            if (Run(name, arguments))
            {
                return;
            }
        }
    }

    // The programs of the system that show a message. A Linux desktop has one of them as a rule.
    private static (string Name, string[] Arguments)[] MessagePrograms(string text)
        => OperatingSystem.IsMacOS()
            ? [("/usr/bin/osascript", ["-e", "on run argv", "-e", "display alert (item 1 of argv) message (item 2 of argv) as critical", "-e", "end run", ApplicationIdentity.Name, text])]
            : [("zenity", ["--error", "--no-markup", $"--title={ApplicationIdentity.Name}", $"--text={text}"]),
                ("kdialog", ["--title", ApplicationIdentity.Name, "--error", text]),
                ("xmessage", ["-center", text]),
                ("notify-send", [ApplicationIdentity.Name, text])];

    private static bool Run(string name, string[] arguments)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(name, arguments: arguments) { UseShellExecute = false });
            process?.WaitForExit();
            return process is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}

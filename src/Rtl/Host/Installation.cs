using System.Collections.Concurrent;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Aow.Rtl.LegacyApplication;

namespace Aow.Rtl;

public static class RtlHost
{
    private static readonly AsyncLocal<ILoggerFactory?> s_loggerFactory = new();
    // The loggers of each factory, found by reference. A weak table takes the factory's identity
    // hash on the game thread (issue 417). The ephemeron entries keep the weak table's lifetime: a
    // logger that refers to its factory does not keep the factory alive.
    private static readonly EphemeronList<ILoggerFactory, ConcurrentDictionary<string, ILogger>> s_loggers = new();

    public static IFileSystem Files { get; set; } = new PhysicalFileSystem();
    public static IClock Clock { get; set; } = new SystemClock();

    public static ISettingsStore? Settings { get; set; }
    public static IDialogService? Dialogs { get; set; }
    public static IShellService? Shell { get; set; }
    public static IClipboardService Clipboard { get; set; } = EmptyClipboard.Instance;

    public static ILoggerFactory GlobalLoggerFactory { get; set; } = NullLoggerFactory.Instance;

    public static ILoggerFactory LoggerFactory
    {
        get => s_loggerFactory.Value ?? GlobalLoggerFactory;
        set => GlobalLoggerFactory = value ?? NullLoggerFactory.Instance;
    }

    public static ILogger Logger => LoggerFor("OpenAoW");

    public static ILogger LoggerFor(string category)
    {
        ILoggerFactory factory = LoggerFactory;
        return Loggers(factory).GetOrAdd(category, static (name, current) => current.CreateLogger(name), factoryArgument: factory);
    }

    private static ConcurrentDictionary<string, ILogger> Loggers(ILoggerFactory factory)
        => s_loggers.GetOrAdd(factory, create: static () => new ConcurrentDictionary<string, ILogger>());

    public static IDisposable IsolateLoggerFactory(ILoggerFactory factory)
    {
        ILoggerFactory? previous = s_loggerFactory.Value;
        s_loggerFactory.Value = factory;
        return new LoggerFactoryScope(previous);
    }

    /// <summary>The installed host's choice of written extensions (IRtlHost.WritesOwnExtensions).</summary>
    public static bool WritesOwnExtensions { get; set; } = true;

    // The installed host's choice (IRtlHost.PlayerSeesFiles). A test on one flow does not change another.
    private static readonly AsyncLocal<bool?> s_playerSeesFiles = new();

    private static bool ProcessPlayerSeesFiles { get; set; } = true;

    public static bool PlayerSeesFiles
    {
        get => s_playerSeesFiles.Value ?? ProcessPlayerSeesFiles;
        private set => ProcessPlayerSeesFiles = value;
    }

    public static IDisposable IsolatePlayerSeesFiles(bool sees)
    {
        bool? previous = s_playerSeesFiles.Value;
        s_playerSeesFiles.Value = sees;
        return new PlayerSeesFilesScope(previous);
    }

    /// <summary>The host's choice before the host object exists. <see cref="InstallHost"/> sets the same choice again.</summary>
    public static void ChoosePlayerSeesFiles(bool sees) => PlayerSeesFiles = sees;

    /// <summary>
    /// The path a player message names. A desktop keeps <paramref name="path"/>. A phone names a file
    /// inside the player folder by its file name, and names no other path.
    /// </summary>
    public static string PlayerPath(string path)
    {
        if (PlayerSeesFiles)
        {
            return path;
        }

        if (path.Length == 0 || Files.UserDirectory is not { Length: > 0 } folder || !LiesIn(path, folder: folder))
        {
            return "";
        }

        // The folder itself is where the player already is. A message does not repeat it.
        return HostNameComparer.OrdinalIgnoreCase.Equals(Flat(path), y: Flat(folder)) ? "" : Leaf(path);
    }

    /// <summary><see cref="PlayerPath"/> of the host path of <paramref name="path"/>.</summary>
    public static string PlayerHostPath(string path) => PlayerPath(Files.HostPath(path));

    /// <summary>
    /// A relative name in a player message. A desktop keeps <paramref name="path"/>. A phone keeps the file name.
    /// </summary>
    public static string PlayerFileName(string path) => PlayerSeesFiles ? path : Leaf(path);

    /// <summary>
    /// The reason a player message names. A desktop keeps <paramref name="reason"/>. A phone keeps it when it names no folder.
    /// </summary>
    public static string PlayerReason(string reason)
        => PlayerSeesFiles || KeepsReason(reason) ? reason : "";

    // A separator or the player folder's own name is a path. The phone leaves that reason out.
    private static bool KeepsReason(string reason)
        => reason.Length > 0
            && reason.IndexOfAny(['\\', '/']) < 0
            && (Files.UserDirectory is not { Length: > 0 } folder
                || Leaf(folder) is not { Length: > 0 } name
                || !HasFolderName(reason, name));

    /// <summary>
    /// The open sentence with the path a player can use, or <paramref name="closed"/> when that path is empty.
    /// A desktop fills <paramref name="text"/> with <paramref name="path"/> unchanged.
    /// </summary>
    public static string PlayerText(string text, string closed, string path)
    {
        if (PlayerSeesFiles)
        {
            return PortMessage.Format(text, arguments: [path]);
        }

        string shown = PlayerPath(path);
        return shown.Length == 0 ? PortMessage.Translate(closed) : PortMessage.Format(text, arguments: [shown]);
    }

    /// <summary>The two-path form of <see cref="PlayerText(string, string, string)"/>.</summary>
    public static string PlayerText(string text, string closed, string first, string second)
    {
        if (PlayerSeesFiles)
        {
            return PortMessage.Format(text, arguments: [first, second]);
        }

        string shownFirst = PlayerPath(first), shownSecond = PlayerPath(second);
        return shownFirst.Length == 0 || shownSecond.Length == 0
            ? PortMessage.Translate(closed)
            : PortMessage.Format(text, arguments: [shownFirst, shownSecond]);
    }

    // The stored folder and a host path can differ in letter case. Both separators count.
    private static bool LiesIn(string path, string folder)
    {
        string child = Flat(path), parent = Flat(folder);
        return child.Length > 0 && parent.Length > 0
            && (HostNameComparer.OrdinalIgnoreCase.Equals(child, y: parent)
                || (child.Length > parent.Length && child[parent.Length] == '/'
                    && HostNameComparer.OrdinalIgnoreCase.Equals(child[..parent.Length], y: parent)));
    }

    private static bool HasFolderName(string reason, string name)
    {
        for (int i = 0; i <= reason.Length - name.Length; i++)
        {
            if (HostNameComparer.OrdinalIgnoreCase.Equals(reason[i..(i + name.Length)], y: name))
            {
                return true;
            }
        }

        return false;
    }

    private static string Flat(string path) => path.Replace('\\', '/').TrimEnd('/');

    private static string Leaf(string path)
    {
        string trimmed = path.TrimEnd('\\', '/');
        int cut = trimmed.LastIndexOfAny(['\\', '/']);
        return cut < 0 ? trimmed : trimmed[(cut + 1)..];
    }

    // The installed host's choice (IRtlHost.CompressesSaves). A test on one flow does not change another.
    private static readonly AsyncLocal<bool?> s_compressesSaves = new();

    private static bool ProcessCompressesSaves { get; set; }

    public static bool CompressesSaves
    {
        get => s_compressesSaves.Value ?? ProcessCompressesSaves;
        private set => ProcessCompressesSaves = value;
    }

    public static IDisposable IsolateCompressesSaves(bool compresses)
    {
        bool? previous = s_compressesSaves.Value;
        s_compressesSaves.Value = compresses;
        return new CompressesSavesScope(previous);
    }

    public static void InstallHost(IRtlHost host)
    {
        Files = host.Files;
        Clock = host.Clock;
        Settings = host.Settings;
        Dialogs = host.Dialogs;
        WritesOwnExtensions = host.WritesOwnExtensions;
        PlayerSeesFiles = host.PlayerSeesFiles;
        CompressesSaves = host.CompressesSaves;
        Shell = host.Shell;
        Clipboard = host.Clipboard;
        LoggerFactory = host.LoggerFactory;
        Application.ExeName = host.ExecutableName;
        MessageHandler = message => host.Dialogs.Show(new(message, Caption: "", Flags: 0, DefaultResult: 1));
    }

    public static int MessageBox(int handle, string text, string caption, int flags)
    {
        int[] buttons = (flags & 0xF) switch
        {
            1 => [1, 2],
            2 => [3, 4, 5],
            3 => [6, 7, 2],
            4 => [6, 7],
            5 => [4, 2],
            _ => [1]
        };
        int selected = Math.Min((flags >> 8) & 0b11, buttons.Length - 1);
        return (Dialogs ?? throw new InvalidOperationException(text)).Show(new(text, caption, flags, DefaultResult: buttons[selected]));
    }

    private sealed class LoggerFactoryScope(ILoggerFactory? previous) : IDisposable
    {
        public void Dispose() => s_loggerFactory.Value = previous;
    }

    private sealed class PlayerSeesFilesScope(bool? previous) : IDisposable
    {
        public void Dispose() => s_playerSeesFiles.Value = previous;
    }

    private sealed class CompressesSavesScope(bool? previous) : IDisposable
    {
        public void Dispose() => s_compressesSaves.Value = previous;
    }
}

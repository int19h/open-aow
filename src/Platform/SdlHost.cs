using Aow.Game.Host;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aow.Platform;

public sealed class SdlHost : IRtlHost, IDisposable
{
    public SdlHost(string gameRoot, string? userDirectory = null, int scale = 1, bool? fullscreen = null, bool hidden = false, IDialogService? dialogs = null, bool? vsync = null, ILoggerFactory? loggerFactory = null, bool displayModeForced = false, (int Width, int Height)? minimumImage = null, string? settingsDirectory = null, bool scaleForced = false, FullscreenCapability? fullscreenCapability = null)
        : this(gameRoot, userDirectory: userDirectory, scale: scale, fullscreen: fullscreen, hidden: hidden, dialogs: dialogs, vsync: vsync, loggerFactory: loggerFactory, displayModeForced: displayModeForced, reportInputExceptions: false, minimumImage: minimumImage, settingsDirectory: settingsDirectory, playerSeesFiles: true, hasPlayer: true, scaleForced: scaleForced, fullscreenCapability: fullscreenCapability)
    {
    }

    /// <summary>
    /// The host a player runs. An input or drawing error is reported and the game continues.
    /// A test host and the headless host use the constructor, and the error leaves the run.
    /// Without a player (<see cref="StartNotice.HasPlayer"/>) a message goes to the log and gets its default answer.
    /// </summary>
    public static SdlHost ForPlayer(string gameRoot, string? userDirectory = null, int scale = 1, bool? fullscreen = null, bool hidden = false, IDialogService? dialogs = null, bool? vsync = null, ILoggerFactory? loggerFactory = null, bool displayModeForced = false, (int Width, int Height)? minimumImage = null, string? settingsDirectory = null, bool playerSeesFiles = true, bool hasPlayer = true, bool scaleForced = false, FullscreenCapability? fullscreenCapability = null)
        => new(gameRoot, userDirectory: userDirectory, scale: scale, fullscreen: fullscreen, hidden: hidden, dialogs: dialogs, vsync: vsync, loggerFactory: loggerFactory, displayModeForced: displayModeForced, reportInputExceptions: true, minimumImage: minimumImage, settingsDirectory: settingsDirectory, playerSeesFiles: playerSeesFiles, hasPlayer: hasPlayer, scaleForced: scaleForced, fullscreenCapability: fullscreenCapability);

    private SdlHost(string gameRoot, string? userDirectory, int scale, bool? fullscreen, bool hidden, IDialogService? dialogs, bool? vsync, ILoggerFactory? loggerFactory, bool displayModeForced, bool reportInputExceptions, (int Width, int Height)? minimumImage, string? settingsDirectory, bool playerSeesFiles, bool hasPlayer, bool scaleForced, FullscreenCapability? fullscreenCapability)
    {
        PlayerSeesFiles = playerSeesFiles;
        LoggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        GameRoot = Path.GetFullPath(gameRoot);
        LayeredFileSystem files = new(GameRoot, userDirectory: userDirectory ?? DefaultUserDirectory());
        Files = files;
        Settings = new JsonSettingsStore(settingsDirectory ?? files.UserDirectory);
        // Full screen is set while the window is hidden. MainForm shows the window, then presents the first frame.
        (int minimumWidth, int minimumHeight) = minimumImage ?? (640, 480);
        Display = new SdlDisplayHost("OpenAoW", width: minimumWidth, height: minimumHeight, scale: scale, hidden: true)
        {
            DisplayModeForced = displayModeForced,
            ScaleForced = scaleForced,
            FullscreenCapability = fullscreenCapability ?? SdlDisplayHost.DefaultFullscreenCapability,
            ReportInputExceptions = reportInputExceptions,
            CanRevealWhenAsked = !hidden,
        };
        try
        {
            bool startFullscreen = fullscreen ?? (Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Display Mode") is not int mode || mode != 0);
            if (!scaleForced)
            {
                if (Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Scale") is int storedScale && storedScale > 0)
                {
                    Display.Scale = storedScale;
                }
                else if (Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Display Width") is int || Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Display Height") is int)
                {
                    int? legacyWidth = Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Display Width") is int width ? width : null;
                    int? legacyHeight = Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Display Height") is int height ? height : null;
                    (int normalizedWidth, int normalizedHeight) = VideoScale.NormalizeLegacySize(legacyWidth, legacyHeight, minimumWidth, minimumHeight, fullscreen: startFullscreen);
                    (int desktopWidth, int desktopHeight) = Display.DesktopSize;
                    Display.Scale = VideoScale.FromLegacySize(normalizedWidth, normalizedHeight, desktopWidth, desktopHeight, minimumWidth, minimumHeight, fullscreen: startFullscreen).Scale;
                    if (!startFullscreen)
                    {
                        Display.SetWindowedOutputSize(normalizedWidth, normalizedHeight);
                    }
                }
            }

            Display.Fullscreen = startFullscreen;
            // The port's own setting, absent from the original: on unless it reads 0.
            Display.VSync = vsync ?? (Settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\VSync") is not int interval || interval != 0);
        }
        catch
        {
            Display.Dispose();
            throw;
        }
        Dialogs = dialogs ?? new DisplayDialogs(Display, hasPlayer: hasPlayer);
    }

    public static string DefaultUserDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAoW");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "OpenAoW");
        }

        string? xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        return Path.Combine(string.IsNullOrEmpty(xdg) || !Path.IsPathRooted(xdg) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share") : xdg, "openaow");
    }

    public bool PlayerSeesFiles { get; }

    public bool CompressesSaves => SdlDisplayHost.IsMobile;

    public IFileSystem Files { get; }
    public ISettingsStore Settings { get; }
    public IClock Clock { get; } = new SdlClock();
    public ILoggerFactory LoggerFactory { get; }
    public IDialogService Dialogs { get; }
    public IShellService Shell { get; } = new SdlShell();
    public IClipboardService Clipboard { get; } = new SdlClipboard();
    public SdlDisplayHost Display { get; }
    public string GameRoot { get; }
    public string ExecutableName => ((LayeredFileSystem)Files).ExpandPath(Path.Combine(GameRoot, "AoW.exe"));

    public bool IsDisposed => Display.IsDisposed;

    public void Dispose() => Display.Dispose();

    /// <summary>The default browser through SDL_OpenURL. The original ignored the result of ShellExecute.</summary>
    private sealed class SdlShell : IShellService
    {
        public void OpenUrl(string url)
        {
            if (!SDL.SDL3.SDL_OpenURL(url))
            {
                HostLog.Error(RtlHost.LoggerFactory.CreateLogger("OpenAoW.Shell"), text: $"Open URL failed: {url}: {SDL.SDL3.SDL_GetError()}");
            }
        }
    }

    /// <summary>Game message boxes on the window. Each text also goes to the run's log.</summary>
    private sealed class DisplayDialogs : IDialogService
    {
        // The game's catch blocks drop the exception and show only a message (as the original
        // did), so the host keeps the last one thrown on each thread for the log.
        [ThreadStatic] private static Exception? t_last;
        private readonly SdlDisplayHost _display;
        private readonly bool _hasPlayer;

        public DisplayDialogs(SdlDisplayHost display, bool hasPlayer)
        {
            _display = display;
            _hasPlayer = hasPlayer;
            AppDomain.CurrentDomain.FirstChanceException += (_, e) => t_last = e.Exception;
        }

        public int Show(DialogRequest request)
        {
            HostLog.Information(RtlHost.LoggerFor("OpenAoW.Dialogs"), text: $"Message: {request.Text}");
            if (request.Text.StartsWith("Exception", comparisonType: StringComparison.Ordinal) && t_last is { } error)
            {
                HostLog.HostError(RtlHost.LoggerFor("OpenAoW.Dialogs"), error: error, location: "Dialog");
            }

            // Nobody closes a box in a run without a player.
            return _hasPlayer ? _display.ShowMessageBox(request) : request.DefaultResult;
        }
    }
}

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.UI.Commands;
using Aow.Platform.Menus;
using Aow.Rtl;
using Aow.Rtl.Host;
using SDL;
using static SDL.SDL_EventType;
using static SDL.SDL3;

namespace Aow.Platform;

public sealed unsafe class SdlDisplayHost : IDisplayHost, IDisposable
{
    private static int s_owned;

    /// <summary>
    /// Test seam. False is a driver that declines the window icon. Null calls SDL.
    /// </summary>
    internal static bool? IconAcceptedForTests { get; set; }

    /// <summary>Test seam. True throws while preparing the icon, the same failure as a damaged PNG.</summary>
    internal static bool FailIconLoadForTests { get; set; }

    /// <summary>Test seam. A set value replaces the SDL message box. The call still leaves full screen and restores it.</summary>
    internal static int? MessageBoxResultForTests { get; set; }

    /// <summary>Test seam. Runs after the fault border is drawn and before the frame is presented.</summary>
    internal Action? BeforePresentForTests { get; set; }

    internal static bool? TouchIsPhoneForTests { get; set; }
    internal static bool? HasMouseForTests { get; set; }
    internal bool? HasFocusForTests { get; set; }
    internal bool? MouseFocusForTests { get; set; }
    internal (float X, float Y)? MousePositionForTests { get; set; }

    /// <summary>
    /// The environment variable that carries the dispatch key of the window-test process.
    /// The guard does not read it. The game never sets the variable.
    /// </summary>
    internal const string WindowTestProcessVariable = "AOW_SDL_WINDOW_TEST";

    /// <summary>
    /// The playable host reports an exception that leaves a pumped handler and keeps running.
    /// A test window leaves this false, so a defect still fails the run.
    /// </summary>
    internal bool ReportInputExceptions { get; init; }

    // True after the first rejected locked pitch has been logged. Later rejected frames stay quiet.
    private static bool s_reportedLockedPitch;

    // True after the fault border has failed once. Later frames stay quiet.
    private bool _reportedBorder;

    // True from the first picture on.
    private bool _hasPresented;
    private bool _reportedInputThisDrain;

    private readonly int _thread = Environment.CurrentManagedThreadId;
    private SDL_Window* _window;
    private SDL_Renderer* _renderer;
    private SDL_Texture* _texture;
    // The image is the back surface the game draws. Its preferred scale can change in the video
    // dialog, and the output fits it at every resize (graphics.md 7.4).
    private int _width, _height;
    // The glass of the last size event. Events that wait in the queue belong to it (see ReadGlass).
    private Glass _glass;
    private (int Width, int Height)? _ordinaryOutputSize;
    private WindowState? _stateBeforeFullscreen;
    private readonly int _minimumWidth, _minimumHeight;
    private readonly InputMapper _input;
    private readonly TouchGestures _touch;
    private readonly PenInput _pen;
    private readonly WheelUnit _wheelUnit = WheelUnit.Unknown;
    private readonly WheelScroll _wheel;
    private readonly TrackpadPinch _pinch;
    private SDL_PenID _lastPenUpId;
    private ulong _lastPenUpTimestamp;
    private readonly ScreenView _view = new();
    private readonly List<PencilAction> _pendingPencil = [];
    private IDisplayEvents? _events;
    private int _messageBoxDepth;
    private bool _isShown;

    private enum PencilActionKind
    {
        SqueezeBegin,
        SqueezeEnd,
        DoubleTap,
        HoverEnd,
    }

    private readonly record struct PencilAction(PencilActionKind Kind, bool Enabled);

    /// <summary>What lies between a place that SDL reports and a pixel of the output.</summary>
    /// <param name="PointWidth">The window in points. A mouse and a pen count in them, and a finger counts in fractions of them.</param>
    /// <param name="PointHeight">The height of the window in points.</param>
    /// <param name="OutputWidth">The output in pixels.</param>
    /// <param name="OutputHeight">The height of the output in pixels.</param>
    /// <param name="DisplayScale">The output pixels of a point of the display.</param>
    /// <param name="IsFullscreen">The image fits the whole output.</param>
    private readonly record struct Glass(int PointWidth, int PointHeight, int OutputWidth, int OutputHeight, float DisplayScale, bool IsFullscreen);

    /// <summary>True when <see cref="Reveal"/> shows the window. The constructor shows immediately when it is not created hidden.</summary>
    internal bool CanRevealWhenAsked { get; init; }

    /// <summary>
    /// Runs when the system puts the application into the background or ends it. The system can stop
    /// the process as soon as this returns, so it saves what is lost otherwise. It runs on the
    /// window thread, inside a call into SDL. An exception from it goes to the log.
    /// </summary>
    internal Action? Suspending { get; set; }

    /// <summary>Runs before a message box opens, on the window thread. The iOS host finishes the turn of the screen in it.</summary>
    public Action? MessageBoxOpening { get; set; }

    // The event watch reaches this host through it. It is allocated while the watch is registered.
    private GCHandle _watchHandle;

    public bool IsClosed { get; private set; }

    public bool IsDisposed { get; private set; }

    // On a phone the system sizes and places the one window, and SDL answers a size, a minimum size or
    // a position with an unsupported error. Text input there opens the on-screen keyboard, so it does
    // not follow the focus.
    internal static bool IsMobile => OperatingSystem.IsIOS() || OperatingSystem.IsAndroid();

    public SdlDisplayHost(string title, int width = 640, int height = 480, int scale = 1, bool hidden = false)
    {
        if (width <= 0 || height <= 0 || scale < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        _input = new InputMapper();
        _touch = new TouchGestures(_input, isPhone: TouchIsPhoneForTests ?? IsMobile);
        _pen = new PenInput(_input, _touch);
        // The game leaves the guard unset and pays one null check here.
        SdlTestStartGuard.Guard?.Invoke(SdlSubsystemStart.Video);

        if (Interlocked.CompareExchange(ref s_owned, value: 1, comparand: 0) != 0)
        {
            throw new InvalidOperationException("One SDL window is supported.");
        }

        try
        {
            // The application id matches the macOS bundle identifier and the Linux desktop file name.
            SdlApplication.Apply();
            // Real pixels on a scaled Windows desktop, instead of a bitmap the system stretches.
            _ = SDL_SetHint("SDL_WINDOWS_DPI_AWARENESS", "permonitorv2");
            // Fingers reach the game through TouchGestures, not as SDL's one-button mouse.
            _ = SDL_SetHint("SDL_TOUCH_MOUSE_EVENTS", "0");
            // A phone or a tablet also gets a finger from SDL for each left click of a mouse or a trackpad.
            // The click is enough, or it counts twice: a check box changes and changes back.
            // macOS reports the fingers on a trackpad as such a finger too, and this keeps them out.
            _ = SDL_SetHint(SDL_HINT_MOUSE_TOUCH_EVENTS, "0");
            if (IsMobile)
            {
                // SDL reports a pencil as a finger and as a mouse. The finger is enough, or each tap clicks twice.
                _ = SDL_SetHint(SDL_HINT_PEN_MOUSE_EVENTS, "0");
            }

            Check(SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO));
            string? videoDriver = SDL_GetCurrentVideoDriver();
            if (WheelUnit.Find(videoDriver) is { } wheelUnit)
            {
                _wheelUnit = wheelUnit;
            }
            else
            {
                HostLog.Information(RtlHost.Logger, text: $"SDL: the wheel of the video driver {videoDriver} is not known, the map moves slowly");
            }

            _wheel = new WheelScroll(_input, unit: _wheelUnit, view: _view);
            _pinch = new TrackpadPinch(videoDriver);
            _watchHandle = GCHandle.Alloc(this);
            Check(SDL_AddEventWatch(&WatchEvent, userdata: GCHandle.ToIntPtr(_watchHandle)));
            if (IsMobile)
            {
                // The iPad asks once, when its pointer enters the view, so this comes before the first movement.
                ShowSystemCursor(false);
            }

            _width = _minimumWidth = width;
            _height = _minimumHeight = height;
            // The window starts hidden at the minimum image, takes its size at the scale and its place
            // on the desktop below, and shows only then, so no small window flashes first.
            _window = SDL_CreateWindow(title, w: width, h: height, flags: SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY | SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            if (_window is null)
            {
                throw Error();
            }

            // The window icon is decoration. A driver that declines it, and a damaged PNG, leave the game running.
            ApplyWindowIcon(_window);

            _renderer = SDL_CreateRenderer(_window, name: (byte*)null);
            if (_renderer is null)
            {
                throw Error();
            }

            // The window coordinates are points. On a high-density display a point is several pixels,
            // and the scale counts pixels, so the window is sized again in points for its pixel size.
            // A phone's window always fills the screen, so the scale is taken as asked.
            RequestedScale = scale;
            AppliedScale = IsMobile ? scale : FittingScale(scale);
            _minimumScale = AppliedScale;
            if (Scale != scale)
            {
                HostLog.Information(RtlHost.Logger, text: $"SDL: scale {scale} puts {width} by {height} past the desktop, the run uses scale {Scale}");
            }

            if (!IsMobile)
            {
                int pointWidth = ToPoints(checked(width * Scale));
                int pointHeight = ToPoints(checked(height * Scale));
                Check(SDL_SetWindowSize(_window, w: pointWidth, h: pointHeight));
                PlaceWindow(pointWidth, pointHeight);
            }

            if (OperatingSystem.IsAndroid())
            {
                // This hides the system's bars. The image follows the window, as a desktop window's does.
                Check(SDL_SetWindowFullscreen(_window, fullscreen: true));
            }

            if (!hidden)
            {
                Check(SDL_ShowWindow(_window));
                _isShown = true;
            }

            Check(SDL_SetRenderDrawColor(_renderer, r: 0, g: 0, b: 0, a: 255));
            SetMinimumWindowSize();
            CreateTexture();
            CaptureOrdinaryWindowSize();
            _glass = ReadGlass();
            if (HasFocus && !IsMobile)
            {
                Check(SDL_StartTextInput(_window));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal static string DroppedFile(SDL_Event sdlEvent) => Marshal.PtrToStringUTF8((nint)sdlEvent.drop.data) ?? "";

    internal static void ApplyWindowIcon(SDL_Window* window)
    {
        if (OperatingSystem.IsMacOS() && RunningInMacBundle())
        {
            return;
        }

        try
        {
            if (FailIconLoadForTests)
            {
                throw new InvalidOperationException("The window icon failed to decode.");
            }

            bool accepted = IconAcceptedForTests ?? SetWindowIcon(window);
            if (!accepted)
            {
                HostLog.Warning(RtlHost.Logger, text: $"SDL: window icon declined: {SDL_GetError()}");
            }
        }
        catch (Exception exception)
        {
            HostLog.Warning(RtlHost.Logger, text: $"SDL: window icon unavailable: {exception.Message}");
        }
    }

    internal static bool RunningInMacBundle()
    {
        string? executableDirectory = Path.GetDirectoryName(Environment.ProcessPath);
        return executableDirectory is not null
            && new DirectoryInfo(executableDirectory) is { Name: "MacOS" } directory
            && directory.Parent is { Name: "Contents", Parent: { } bundle } contents
            && bundle.Extension.Equals(".app", comparisonType: StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(contents.FullName, "Info.plist"));
    }

    private static bool SetWindowIcon(SDL_Window* window)
    {
        using IconSurface icon = IconSurface.Create();
        return SDL_SetWindowIcon(window, icon: icon.Surface);
    }

    private static InvalidOperationException Error() => new($"SDL: {SDL_GetError()}");

    private static void Check(SDLBool result)
    {
        if (!result)
        {
            throw Error();
        }
    }

    private void OnThread()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, instance: this);
        if (_thread != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("SDL calls belong to the window thread.");
        }
    }

    /// <summary>The window's size in pixels, which the scale divides (a point can be several pixels).</summary>
    private (int Width, int Height) WindowPixelSize()
    {
        int width, height;
        Check(SDL_GetWindowSizeInPixels(_window, w: &width, h: &height));
        return (width, height);
    }

    private bool HasOrdinaryWindowState
        => !IsMobile && !Fullscreen && (SDL_GetWindowFlags(_window) & (SDL_WindowFlags.SDL_WINDOW_MAXIMIZED | SDL_WindowFlags.SDL_WINDOW_MINIMIZED)) == 0;

    private void CaptureOrdinaryWindowSize()
    {
        if (HasOrdinaryWindowState)
        {
            _ordinaryOutputSize = WindowPixelSize();
        }
    }

    internal (int Width, int Height)? WindowSizeToStore
        => IsMobile || FullscreenCapability != FullscreenCapability.Changeable || DisplayModeForced || ScaleForced || (SDL_GetWindowFlags(_window) & (SDL_WindowFlags.SDL_WINDOW_MAXIMIZED | SDL_WindowFlags.SDL_WINDOW_MINIMIZED)) != 0
            ? null
            : _ordinaryOutputSize;

    internal WindowState CurrentWindowState => _stateBeforeFullscreen ?? StateFromFlags(SDL_GetWindowFlags(_window));

    private static WindowState StateFromFlags(SDL_WindowFlags flags)
        => (flags & SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) != 0 ? WindowState.Maximized : WindowState.Normal;

    public (int Width, int Height) OutputSize
    {
        get
        {
            OnThread();
            int width, height;
            Check(SDL_GetCurrentRenderOutputSize(_renderer, w: &width, h: &height));
            return (width, height);
        }
    }

    private void LogGeometry(string reason)
    {
        (int desktopWidth, int desktopHeight) = DesktopSize;
        (int pixelWidth, int pixelHeight) = WindowPixelSize();
        int pointWidth, pointHeight;
        Check(SDL_GetWindowSize(_window, w: &pointWidth, h: &pointHeight));
        HostLog.Information(RtlHost.Logger, text: $"SDL: {reason}: desktop {desktopWidth} by {desktopHeight} pixels, window {pointWidth} by {pointHeight} points and {pixelWidth} by {pixelHeight} pixels, picture {_width} by {_height}, scale {Scale}");
    }

    // Window coordinates for a size in pixels, rounded up so that the window holds the pixels.
    private int ToPoints(int pixels)
    {
        float density = SDL_GetWindowPixelDensity(_window);
        return density > 0 ? (int)Math.Ceiling(pixels / density) : pixels;
    }

    // The minimum window holds the minimum image at the scale. A change of pixel density (a move to
    // another display) changes it in points.
    private void SetMinimumWindowSize()
    {
        SystemWindow?.SetSmallest(checked(_minimumWidth * _minimumScale), checked(_minimumHeight * _minimumScale));
        if (!IsMobile)
        {
            Check(SDL_SetWindowMinimumSize(_window, min_w: ToPoints(checked(_minimumWidth * _minimumScale)), min_h: ToPoints(checked(_minimumHeight * _minimumScale))));
        }
    }

    // The owner's decision (issue 454, graphics.md 7.4): when the minimum image at the requested
    // scale does not fit the desktop's usable area less the window frame, the run takes the largest
    // scale that fits, at least 1. A later output resize applies the same fit and restores the request.
    private int FittingScale(int requested)
    {
        SDL_Rect usable;
        if (!SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(_window), rect: &usable))
        {
            HostLog.Information(RtlHost.Logger, text: $"SDL: desktop usable area unknown ({SDL_GetError()}), the run keeps scale {requested}");
            return requested;
        }

        (int top, int left, int bottom, int right, bool measured) = WindowFrame();
        float density = SDL_GetWindowPixelDensity(_window);
        int scale = FittingScale(requested, usableWidth: usable.w, usableHeight: usable.h, top, left, bottom, right, density, _minimumWidth, _minimumHeight);
        HostLog.Information(RtlHost.Logger, text: $"SDL: usable area {usable.w} by {usable.h} points, window frame {(measured ? "measured" : "unknown, allowance")} top {top} left {left} bottom {bottom} right {right}, density {density}, scale {scale}");
        return scale;
    }

    // Only the start centers the framed window. A resize keeps the top left.
    // The size counts as applied when SDL_GetWindowSize returns the requested size, whatever the sync says.
    // The size wait calls sync once. While the size differs, its events are pumped and it is read again, for at most half a second.
    // A size that still differs uses the requested size, and that start does not wait for the place.
    // Only the answer that the compositor owns the place is accepted. Every other refusal is an error.
    private void PlaceWindow(int requestedWidth, int requestedHeight)
    {
        if (IsMobile)
        {
            return;
        }

        _ = SDL_SyncWindow(_window);
        (int width, int height, bool sizeApplied) = SizeForPlace(requestedWidth, requestedHeight, readSize: ReadSize, pump: SDL_PumpEvents);
        if (!sizeApplied)
        {
            HostLog.Information(RtlHost.Logger, text: $"SDL: the window is {width} by {height}, the place uses {requestedWidth} by {requestedHeight}");
            width = requestedWidth;
            height = requestedHeight;
        }

        SDL_DisplayID display = SDL_GetDisplayForWindow(_window);
        SDL_Rect usable;
        bool placed;
        if (!SDL_GetDisplayUsableBounds(display, rect: &usable))
        {
            HostLog.Information(RtlHost.Logger, text: $"SDL: desktop usable area unknown ({SDL_GetError()}), the window is centered on display {display}");
            placed = TryPlace(x: SDL_WINDOWPOS_CENTERED_DISPLAY(display), y: SDL_WINDOWPOS_CENTERED_DISPLAY(display));
        }
        else
        {
            (int top, int left, int bottom, int right, _) = WindowFrame();
            int x = usable.x + left + ((usable.w - left - right - width) / 2), y = usable.y + top + ((usable.h - top - bottom - height) / 2);
            placed = TryPlace(x, y);
        }

        if (placed && sizeApplied && !SDL_SyncWindow(_window))
        {
            HostLog.Information(RtlHost.Logger, text: $"SDL: the window place was not applied ({SyncDetail()})");
        }

        (int Width, int Height) ReadSize()
        {
            int readWidth, readHeight;
            Check(SDL_GetWindowSize(_window, w: &readWidth, h: &readHeight));
            return (readWidth, readHeight);
        }
    }

    /// <summary>The size a place uses. Applied is true when a read returns the requested size.
    /// The first read does not wait. While the size differs, the pump runs and one step is waited,
    /// for at most the budget. A size that is already right does not wait. A test that advances
    /// time passes the clock and the wait. The product passes neither.</summary>
    internal static (int Width, int Height, bool Applied) SizeForPlace(
        int requestedWidth,
        int requestedHeight,
        Func<(int Width, int Height)> readSize,
        Action pump,
        Func<long>? milliseconds = null,
        Action<int>? wait = null,
        int budgetMilliseconds = 500,
        int stepMilliseconds = 20)
    {
        long started = Stopwatch.GetTimestamp();
        Func<long> clock = milliseconds ?? (() => (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        Action<int> pause = wait ?? Thread.Sleep;
        (int width, int height) = readSize();
        while (width != requestedWidth || height != requestedHeight)
        {
            if (clock() >= budgetMilliseconds)
            {
                break;
            }

            pump();
            long elapsed = clock();
            if (elapsed >= budgetMilliseconds)
            {
                (width, height) = readSize();
                break;
            }

            pause(Math.Min(stepMilliseconds, budgetMilliseconds - (int)elapsed));
            (width, height) = readSize();
        }

        return (width, height, width == requestedWidth && height == requestedHeight);
    }

    // A false sync often sets no SDL error. The log then names the wait instead of an empty cause.
    private static string SyncDetail()
    {
        string error = SDL_GetError() ?? "";
        return error.Length == 0 ? "the wait ended before the window matched" : error;
    }

    /// <summary>True when SDL refused a place because the compositor owns it.</summary>
    internal static bool CompositorDeclinedPlace(string error)
        => error.Contains("cannot position non-popup windows", comparisonType: StringComparison.Ordinal);

    // A false place with that refusal keeps the compositor's place. Any other false result is an error.
    private bool TryPlace(int x, int y)
    {
        if (SDL_SetWindowPosition(_window, x, y))
        {
            return true;
        }

        string error = SDL_GetError() ?? "";
        if (CompositorDeclinedPlace(error))
        {
            HostLog.Information(RtlHost.Logger, text: $"SDL: the compositor keeps the window place ({error})");
            return false;
        }

        throw Error();
    }

    /// <summary>The frame SDL allows for top, sides and bottom when it cannot measure the window's
    /// frame at start (X11 and Wayland decorate the window late): a title bar and a border of a
    /// common desktop, in points, so that an unknown frame never lets the window pass the desktop.</summary>
    public const int FrameAllowanceTop = 64, FrameAllowanceEdge = 16;

    // The window's frame in points, or the allowance when the platform cannot tell yet.
    private (int Top, int Left, int Bottom, int Right, bool Measured) WindowFrame()
    {
        int top, left, bottom, right;
        return SDL_GetWindowBordersSize(_window, top: &top, left: &left, bottom: &bottom, right: &right)
            ? (top, left, bottom, right, true)
            : (FrameAllowanceTop, FrameAllowanceEdge, FrameAllowanceEdge, FrameAllowanceEdge, false);
    }

    /// <summary>The largest scale at most the requested one at which the minimum image and the window's
    /// frame fit the usable area, at least 1 (graphics.md 7.4).</summary>
    internal static int FittingScale(int requested, int usableWidth, int usableHeight, int top, int left, int bottom, int right, float density, int minimumWidth, int minimumHeight)
    {
        density = density > 0 ? density : 1;
        int pixelWidth = (int)((usableWidth - left - right) * density), pixelHeight = (int)((usableHeight - top - bottom) * density);
        return Math.Clamp(Math.Min(pixelWidth / minimumWidth, pixelHeight / minimumHeight), 1, requested);
    }

    // Windowed, the image sits at the run's scale, centered in what the pixel division leaves over,
    // while the window holds the minimum size. A window held below it (a compositor that ignores the
    // minimum, a move to a smaller display) and full screen take the largest whole scale that fits,
    // so the whole image shows (graphics.md 7.4).
    private DisplayViewport ViewportOn(Glass glass)
        => glass.IsFullscreen || glass.OutputWidth < _width * Scale || glass.OutputHeight < _height * Scale
            ? DisplayViewport.Fit(_width, _height, glass.OutputWidth, glass.OutputHeight)
            : new(Width: _width, Height: _height, Scale: Scale, Left: (glass.OutputWidth - (_width * Scale)) / 2, Top: (glass.OutputHeight - (_height * Scale)) / 2, OutputWidth: glass.OutputWidth, OutputHeight: glass.OutputHeight);

    /// <summary>
    /// The image on the glass that the input belongs to. SDL has the new size of a window while events from before it
    /// still wait in the queue, so every place of an event is computed with this. Drawing uses the real output.
    /// </summary>
    private DisplayViewport Viewport => ViewportOn(_glass);

    /// <summary>
    /// Reads the real window. The result becomes the glass of the input together with the image: when the size event is
    /// handled, when the game gives the image another size, and at the end of a drain, when no event waits any more.
    /// </summary>
    private Glass ReadGlass()
    {
        int pointWidth, pointHeight;
        Check(SDL_GetWindowSize(_window, w: &pointWidth, h: &pointHeight));
        (int outputWidth, int outputHeight) = OutputSize;
        float displayScale = SDL_GetWindowDisplayScale(_window);
        return new(pointWidth, pointHeight, outputWidth, outputHeight, DisplayScale: displayScale > 0 ? displayScale : 1, IsFullscreen: Fullscreen);
    }

    // SDL_RenderCoordinatesFromWindow does the same with the real window.
    private (float X, float Y) ToGlass(float x, float y)
        => (x * _glass.OutputWidth / Math.Max(_glass.PointWidth, 1), y * _glass.OutputHeight / Math.Max(_glass.PointHeight, 1));

    private (float X, float Y) ToWindow(float x, float y)
        => (x * _glass.PointWidth / Math.Max(_glass.OutputWidth, 1), y * _glass.PointHeight / Math.Max(_glass.OutputHeight, 1));

    private (float X, float Y) ToOutput(float x, float y)
    {
        (float glassX, float glassY) = ToGlass(x, y);
        return _view.ToImage(glassX, glassY);
    }

    // The output pixels of a point of the display. The zoom of a phone's view makes each pixel of the image larger.
    private float PixelsPerPoint => _glass.DisplayScale / _view.Zoom;

    private (int X, int Y, bool Inside) Map(float x, float y)
    {
        (float outputX, float outputY) = ToOutput(x, y);
        return Viewport.Map(outputX, outputY);
    }

    private void MouseUsed(SDL_MouseID which, IDisplayEvents sink)
    {
        if (which != SDL_PEN_MOUSEID)
        {
            _pen.HoverEnd(sink);
        }

        _touch.MouseUsed();
    }

    /// <summary>The size the game's screen has, in game pixels. Windowed it is the window's pixel
    /// size divided by the scale, at least the minimum image, so the back surfaces follow the
    /// window as the original's windowed display controller followed its form's client area. In
    /// full screen it is the image the game chose.</summary>
    public (int Width, int Height) ClientSize
    {
        get
        {
            OnThread();
            if (Fullscreen)
            {
                return (_width, _height);
            }

            (int pixelWidth, int pixelHeight) = WindowPixelSize();
            return (Math.Max(_minimumWidth, pixelWidth / Scale), Math.Max(_minimumHeight, pixelHeight / Scale));
        }
    }

    /// <summary>The smallest image a window shows, the size the window was created for.</summary>
    public (int Width, int Height) MinimumImage => (_minimumWidth, _minimumHeight);

    private int AppliedScale { get; set; }

    private int _minimumScale;

    public ISystemWindow? SystemWindow
    {
        get;
        set
        {
            OnThread();
            field = value;
            _minimumScale = IsMobile
                ? VideoScale.Fit(RequestedScale, DesktopSize.Width, DesktopSize.Height, _minimumWidth, _minimumHeight)
                : FittingScale(RequestedScale);
            SetMinimumWindowSize();
            ApplyScale(growWindow: false);
        }
    }

    public bool FullscreenForDialog => SystemWindow?.FillsScreen ?? Fullscreen;

    /// <summary>Window pixels per game pixel. The setter keeps the request when the current output has to fit it.</summary>
    public int Scale
    {
        get => AppliedScale;
        set
        {
            OnThread();
            ArgumentOutOfRangeException.ThrowIfLessThan(value, other: 1);
            RequestedScale = value;
            ApplyScale(growWindow: true);
        }
    }

    public int RequestedScale { get; private set; }

    internal static FullscreenCapability DefaultFullscreenCapability => OperatingSystem.IsAndroid()
        ? FullscreenCapability.Hidden
        : OperatingSystem.IsIOS() ? FullscreenCapability.ReadOnly : FullscreenCapability.Changeable;

    public FullscreenCapability FullscreenCapability { get; init; } = DefaultFullscreenCapability;

    private void ApplyScale(bool growWindow)
    {
        (int desktopWidth, int desktopHeight) = DesktopSize;
        int desiredScale = IsMobile
            ? VideoScale.Fit(RequestedScale, desktopWidth, desktopHeight, _minimumWidth, _minimumHeight)
            : FittingScale(RequestedScale);
        bool minimumChanged = desiredScale != _minimumScale;
        _minimumScale = desiredScale;
        if (minimumChanged || !IsMobile)
        {
            SetMinimumWindowSize();
        }

        (int outputWidth, int outputHeight) = OutputSize;
        int fitted = IsMobile || Fullscreen
            ? VideoScale.Fit(RequestedScale, outputWidth, outputHeight, _minimumWidth, _minimumHeight)
            : FittingScale(RequestedScale);
        if (!growWindow && !Fullscreen)
        {
            fitted = Math.Min(fitted, VideoScale.Fit(RequestedScale, outputWidth, outputHeight, _minimumWidth, _minimumHeight));
        }

        bool changed = fitted != AppliedScale;
        AppliedScale = fitted;
        if (growWindow && !IsMobile && !Fullscreen)
        {
            (int pixelWidth, int pixelHeight) = WindowPixelSize();
            int targetWidth = Math.Max(pixelWidth, _minimumWidth * _minimumScale);
            int targetHeight = Math.Max(pixelHeight, _minimumHeight * _minimumScale);
            if (targetWidth != pixelWidth || targetHeight != pixelHeight)
            {
                Check(SDL_SetWindowSize(_window, w: ToPoints(targetWidth), h: ToPoints(targetHeight)));
                if (HasOrdinaryWindowState)
                {
                    _ordinaryOutputSize = (targetWidth, targetHeight);
                }
            }
        }

        if (_events is null)
        {
            // The start. No event waits for the old size.
            _glass = ReadGlass();
        }
        else if (changed && _events is { } sink)
        {
            GlassChanged(SDL_GetTicksNS() / 1_000_000, sink);
        }
    }

    // The place of a pen, a finger or a pinch belongs to the old image.
    private void GlassChanged(ulong milliseconds, IDisplayEvents sink)
    {
        CallHandler(() => _pen.DisplayChanged(milliseconds, Viewport, sink));
        CallHandler(() => _touch.DisplayChanged(milliseconds, Viewport, sink));
        _view.ReleaseFingers();
    }

    // What the fingers of a pinch did before counts on the old glass. Everything after this line has the new one.
    // Resize asks full screen to read the real output again.
    private void WindowSizeChanged(ulong milliseconds, IDisplayEvents sink)
    {
        ApplyPinch(sink);
        _glass = ReadGlass();
        ApplyScale(growWindow: false);
        CaptureOrdinaryWindowSize();
        GlassChanged(milliseconds, sink);
        (int width, int height) = ClientSize;
        CallHandler(() => sink.Resize(width, height));
        LogGeometry("window size");
    }

    // The queue is empty, so the glass of the input is the real one from here. A system that changed the window without a
    // size event is found here, such as full screen on a window of the same size.
    private void CatchUpWithWindow(IDisplayEvents sink)
    {
        Glass glass = ReadGlass();
        if (glass == _glass)
        {
            return;
        }

        ulong milliseconds = SDL_GetTicksNS() / 1_000_000;
        if ((glass.OutputWidth, glass.OutputHeight) != (_glass.OutputWidth, _glass.OutputHeight))
        {
            WindowSizeChanged(milliseconds, sink);
            return;
        }

        _glass = glass;
        GlassChanged(milliseconds, sink);
    }

    public (int Width, int Height) DesktopSize
    {
        get
        {
            OnThread();
            if (SystemWindow is { } systemWindow)
            {
                return systemWindow.ScreenPixels;
            }

            SDL_DisplayMode* mode = SDL_GetDesktopDisplayMode(SDL_GetDisplayForWindow(_window));
            return mode is null
                ? throw Error()
                : ((int Width, int Height))((int)(mode->w * mode->pixel_density), (int)(mode->h * mode->pixel_density));
        }
    }

    public IReadOnlyList<(int Width, int Height)> FullscreenSizes
    {
        get
        {
            (int width, int height) = Fullscreen ? OutputSize : DesktopSize;
            return PixelFormats.IntegerScaleSizes(width, height);
        }
    }

    public void Reveal()
    {
        if (_isShown || !CanRevealWhenAsked || IsDisposed || _window is null)
        {
            return;
        }

        OnThread();
        Check(SDL_ShowWindow(_window));
        _isShown = true;
    }

    internal void SetWindowedOutputSize(int width, int height)
    {
        OnThread();
        if (IsMobile)
        {
            return;
        }

        int maximumWidth = width, maximumHeight = height;
        SDL_Rect usable;
        if (SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(_window), rect: &usable))
        {
            (int top, int left, int bottom, int right, _) = WindowFrame();
            float density = SDL_GetWindowPixelDensity(_window);
            maximumWidth = (int)((usable.w - left - right) * density);
            maximumHeight = (int)((usable.h - top - bottom) * density);
        }

        width = Math.Max(_minimumWidth, Math.Min(width, maximumWidth));
        height = Math.Max(_minimumHeight, Math.Min(height, maximumHeight));
        Check(SDL_SetWindowSize(_window, w: ToPoints(width), h: ToPoints(height)));
        _ordinaryOutputSize = (width, height);
        ApplyScale(growWindow: false);
    }

    internal void RememberWindowState(WindowState state)
        => _stateBeforeFullscreen = state == WindowState.Minimized ? WindowState.Normal : state;

    internal void RestoreWindowState(WindowState state)
    {
        OnThread();
        if (IsMobile)
        {
            return;
        }

        if (state == WindowState.Maximized)
        {
            Check(SDL_MaximizeWindow(_window));
        }
    }

    public void ResizeImage(int newWidth, int newHeight)
    {
        OnThread();
        if (newWidth <= 0 || newHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newWidth));
        }

        if (_width == newWidth && _height == newHeight)
        {
            return;
        }

        _width = newWidth;
        _height = newHeight;
        // The game lays its windows out for the real window now, so what waits in the queue belongs to it too.
        _glass = ReadGlass();
        LogGeometry("picture size");
        if (_events is { } sink)
        {
            GlassChanged(SDL_GetTicksNS() / 1_000_000, sink);
        }

        CreateTexture();
    }

    public bool HasFocus
    {
        get
        {
            OnThread();
            return HasFocusForTests ?? ((SDL_GetWindowFlags(_window) & SDL_WindowFlags.SDL_WINDOW_INPUT_FOCUS) != 0);
        }
    }

    public bool Fullscreen
    {
        get
        {
            OnThread();
            return !IsMobile && (SDL_GetWindowFlags(_window) & SDL_WindowFlags.SDL_WINDOW_FULLSCREEN) != 0;
        }
        set
        {
            OnThread();
            if (value == Fullscreen || IsMobile)
            {
                return;
            }

            if (value)
            {
                CaptureOrdinaryWindowSize();
                _stateBeforeFullscreen ??= StateFromFlags(SDL_GetWindowFlags(_window));
            }

            Check(SDL_SetWindowFullscreen(_window, fullscreen: value));
            // Wayland applies the state at the next configure. Wait for it so the first frame is not
            // presented in the old state. X11 reports a failed sync here, so only Wayland waits.
            if (SDL_GetCurrentVideoDriver() == "wayland")
            {
                Check(SDL_SyncWindow(_window));
            }

            LogGeometry(value ? "entered full screen" : "left full screen");
            if (!value && _stateBeforeFullscreen is { } state)
            {
                RestoreWindowState(state);
            }
        }
    }

    /// <summary>True when this run's mode came from --fullscreen or --windowed.</summary>
    internal bool DisplayModeForced { get; init; }

    /// <summary>True after the player changes the mode with Alt+Enter or Apply in the video options.</summary>
    internal bool DisplayModeChosenByPlayer { get; private set; }
    internal bool DisplayModeChoiceMayBeStored { get; set; }

    void IDisplayHost.NoteDisplayModeChosenByPlayer()
    {
        DisplayModeChosenByPlayer = true;
        DisplayModeChoiceMayBeStored = true;
    }

    internal bool ScaleForced { get; init; }
    internal bool ScaleChosenByPlayer { get; private set; }
    internal bool ScaleChoiceMayBeStored { get; set; }
    internal bool LargeTitleChoiceMayBeStored { get; set; }

    void IDisplayHost.NoteScaleChosenByPlayer()
    {
        ScaleChosenByPlayer = true;
        ScaleChoiceMayBeStored = true;
    }

    void IDisplayHost.NoteLargeTitleChosenByPlayer() => LargeTitleChoiceMayBeStored = true;

    public bool CursorShown => _pen.IsHovering || !_touch.IsActive;

    public bool EdgeScrollAllowed => _pen.EdgeScrollAllowed;

    public (int X, int Y, bool Inside) PointerPosition()
    {
        OnThread();
        if (_pen.Pointer is { } pen)
        {
            return HasFocus ? Viewport.Map(pen.X, pen.Y) : (-1, -1, false);
        }

        if (_touch.IsActive)
        {
            return HasFocus && _touch.Pointer is { } finger ? Viewport.Map(finger.X, finger.Y) : (-1, -1, false);
        }

        if (!HasFocus || !(MouseFocusForTests ?? (SDL_GetMouseFocus() == _window)))
        {
            return (-1, -1, false);
        }

        if (MousePositionForTests is { } mouse)
        {
            return Map(mouse.X, mouse.Y);
        }

        float x, y;
        _ = SDL_GetMouseState(&x, &y);
        return Map(x, y);
    }

    /// <summary>The menu of the game has Command+V, so the key does not paste a second time.</summary>
    public bool MenuPastes { get => _input.MenuPastes; set => _input.MenuPastes = value; }

    /// <summary>The file dialogs of the system, in front of this window.</summary>
    public ISaveFileDialogs SaveDialogs() => new SdlSaveDialogs(_window);

    public nint UIKitWindowHandle
    {
        get
        {
            OnThread();
            return SDL_GetPointerProperty(SDL_GetWindowProperties(_window), name: SDL_PROP_WINDOW_UIKIT_WINDOW_POINTER, default_value: 0);
        }
    }

    public void PencilSqueeze(PencilSqueezeAction action, bool enabled)
    {
        OnThread();
        if (action == PencilSqueezeAction.Continue || (_messageBoxDepth > 0 && action == PencilSqueezeAction.Begin))
        {
            return;
        }

        _pendingPencil.Add(new PencilAction(action == PencilSqueezeAction.Begin ? PencilActionKind.SqueezeBegin : PencilActionKind.SqueezeEnd, enabled));
    }

    public void PencilDoubleTap(bool enabled)
    {
        OnThread();
        if (_messageBoxDepth == 0)
        {
            _pendingPencil.Add(new PencilAction(PencilActionKind.DoubleTap, enabled));
        }
    }

    public void PencilHoverEnd()
    {
        OnThread();
        _pendingPencil.Add(new PencilAction(PencilActionKind.HoverEnd, Enabled: true));
    }

    public void PencilReleaseNow()
    {
        OnThread();
        ReleasePencil();
    }

    private void ReleasePencil()
    {
        _pendingPencil.Clear();
        if (_events is { } sink)
        {
            CallHandler(() => _pen.SqueezeEnd(SDL_GetTicksNS() / 1_000_000, Viewport, sink));
        }
    }

    private static bool FocusLossPending()
        => SDL_PeepEvents(null, numevents: 0, action: SDL_EventAction.SDL_PEEKEVENT, minType: (uint)SDL_EVENT_WINDOW_FOCUS_LOST, maxType: (uint)SDL_EVENT_WINDOW_FOCUS_LOST) > 0;

    private void DrainPencilActions(IDisplayEvents sink, bool focusLost = false)
    {
        if (_pendingPencil.Count == 0)
        {
            return;
        }

        PencilAction[] actions = [.. _pendingPencil];
        _pendingPencil.Clear();
        foreach (PencilAction action in actions)
        {
            if (action.Kind is not (PencilActionKind.SqueezeEnd or PencilActionKind.HoverEnd)
                && (focusLost || !HasFocus || _messageBoxDepth > 0))
            {
                continue;
            }

            ulong milliseconds = SDL_GetTicksNS() / 1_000_000;
            CallHandler(() =>
            {
                switch (action.Kind)
                {
                    case PencilActionKind.SqueezeBegin:
                        _pen.Squeeze(PencilSqueezeAction.Begin, action.Enabled, milliseconds, Viewport, sink);
                        break;
                    case PencilActionKind.SqueezeEnd:
                        _pen.Squeeze(PencilSqueezeAction.End, action.Enabled, milliseconds, Viewport, sink);
                        break;
                    case PencilActionKind.DoubleTap:
                        _pen.DoubleTap(action.Enabled, milliseconds, Viewport, sink);
                        break;
                    case PencilActionKind.HoverEnd:
                        _pen.HoverEnd(sink);
                        break;
                    default:
                        break;
                }
            });
        }
    }

    /// <summary>Waits for the vertical blank in `Present`, so a frame never tears. The game's own
    /// limiter keeps its 33 ms target (graphics.md 7.2). A driver without vsync leaves it off.</summary>
    public bool VSync
    {
        get
        {
            OnThread();
            int interval;
            Check(SDL_GetRenderVSync(_renderer, vsync: &interval));
            return interval != 0;
        }
        set
        {
            OnThread();
            if (!SDL_SetRenderVSync(_renderer, vsync: value ? 1 : 0))
            {
                HostLog.Warning(RtlHost.Logger, text: $"SDL: vsync unavailable: {SDL_GetError()}");
            }
        }
    }

    /// <summary>The VCL message box as a modal SDL message box (platform.md 9). The buttons follow
    /// `MB_*` in the low four bits of the flags and return their `ID*` value, the icon follows
    /// `MB_ICON*`. Fullscreen leaves for the box and returns after, as the original's dialogs did.
    /// Before the window is shown the box has no owner window, so Windows gives it a taskbar button.</summary>
    public int ShowMessageBox(DialogRequest request)
    {
        OnThread();
        _messageBoxDepth++;
        try
        {
            return ShowMessageBoxModal(request);
        }
        finally
        {
            _messageBoxDepth--;
        }
    }

    private int ShowMessageBoxModal(DialogRequest request)
    {
        ReleasePencil();
        MessageBoxOpening?.Invoke();
        (int Id, string Label)[] buttons = (request.Flags & 0xF) switch
        {
            1 => [(1, "OK"), (2, "Cancel")],
            2 => [(3, "Abort"), (4, "Retry"), (5, "Ignore")],
            3 => [(6, "Yes"), (7, "No"), (2, "Cancel")],
            4 => [(6, "Yes"), (7, "No")],
            5 => [(4, "Retry"), (2, "Cancel")],
            _ => [(1, "OK")]
        };
        SDL_MessageBoxFlags kind = (request.Flags & 0xF0) switch
        {
            0x10 => SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR,
            0x30 => SDL_MessageBoxFlags.SDL_MESSAGEBOX_WARNING,
            _ => SDL_MessageBoxFlags.SDL_MESSAGEBOX_INFORMATION
        };
        bool fullscreen = Fullscreen;
        if (fullscreen)
        {
            Fullscreen = false;
        }

        if (MessageBoxResultForTests is int scripted)
        {
            try
            {
                return scripted;
            }
            finally
            {
                if (fullscreen)
                {
                    Fullscreen = true;
                }
            }
        }

        nint[] labels = [.. buttons.Select(button => Marshal.StringToCoTaskMemUTF8(button.Label))];
        nint title = Marshal.StringToCoTaskMemUTF8(request.Caption.Length > 0 ? request.Caption : "Age of Wonders");
        nint text = Marshal.StringToCoTaskMemUTF8(request.Text);
        try
        {
            SDL_MessageBoxButtonData* buttonData = stackalloc SDL_MessageBoxButtonData[buttons.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                buttonData[i] = new SDL_MessageBoxButtonData
                {
                    flags = (buttons[i].Id == request.DefaultResult ? SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT : 0)
                        | (buttons[i].Id is 2 || buttons.Length == 1 ? SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT : 0),
                    buttonID = buttons[i].Id,
                    text = (byte*)labels[i]
                };
            }

            SDL_MessageBoxData box = new()
            {
                flags = kind | SDL_MessageBoxFlags.SDL_MESSAGEBOX_BUTTONS_LEFT_TO_RIGHT,
                window = _isShown ? _window : null,
                title = (byte*)title,
                message = (byte*)text,
                numbuttons = buttons.Length,
                buttons = buttonData
            };
            int pressed;
            return SDL_ShowMessageBox(&box, buttonid: &pressed) && pressed > 0 ? pressed : request.DefaultResult;
        }
        finally
        {
            foreach (nint label in labels)
            {
                Marshal.FreeCoTaskMem(label);
            }

            Marshal.FreeCoTaskMem(title);
            Marshal.FreeCoTaskMem(text);
            if (fullscreen)
            {
                Fullscreen = true;
            }
        }
    }

    public void ShowSystemCursor(bool show)
    {
        OnThread();
        // The game fills a phone's or a tablet's screen and draws its own cursor for a mouse.
        Check(show && !IsMobile ? SDL_ShowCursor() : SDL_HideCursor());
    }

    private void CreateTexture()
    {
        if (_texture is not null)
        {
            SDL_DestroyTexture(_texture);
        }

        // On Windows the Direct3D renderer samples XRGB8888 directly, so an update does not convert
        // the texture. An XRGB1555 texture made that renderer convert every pixel on each update.
        // Present expands the rows itself (Rgb555Expansion).
        _texture = SDL_CreateTexture(_renderer, format: SDL_PixelFormat.SDL_PIXELFORMAT_XRGB8888, access: SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING, w: _width, h: _height);
        if (_texture is null)
        {
            throw Error();
        }

        Check(SDL_SetTextureScaleMode(_texture, scaleMode: SDL_ScaleMode.SDL_SCALEMODE_NEAREST));
    }

    /// <summary>Clears the once-only locked pitch log. A test calls this before it expects a record.</summary>
    internal static void ResetReportedLockedPitchForTests() => s_reportedLockedPitch = false;

    /// <summary>
    /// True when <paramref name="texturePitch"/> cannot hold one XRGB8888 row of <paramref name="width"/>
    /// pixels. The frame is skipped, and the first rejection in the process writes one log record.
    /// </summary>
    internal static bool RejectLockedPitch(int texturePitch, int width)
    {
        if (texturePitch >= checked(width * 4) && texturePitch % 4 == 0)
        {
            return false;
        }

        // The first rejected pitch is logged. Later rejected frames stay quiet.
        if (!s_reportedLockedPitch)
        {
            s_reportedLockedPitch = true;
            HostLog.Warning(RtlHost.Logger, text: $"SDL: locked texture pitch {texturePitch} cannot hold the XRGB8888 row, the frame is skipped");
        }

        return true;
    }

    public void Present(in LockedSurface backSurface)
    {
        OnThread();
        if (backSurface.Width <= 0 || backSurface.Height <= 0 || backSurface.BitCount != 16 || backSurface.PixelFormatId != PixelFormat.Rgb555 || Math.Abs((long)backSurface.Pitch) < (long)backSurface.Width * 2)
        {
            throw new ArgumentException("The presenter requires 555 rows with a valid pitch.", paramName: nameof(backSurface));
        }

        if (backSurface.Width != _width || backSurface.Height != _height)
        {
            ResizeImage(backSurface.Width, backSurface.Height);
        }

        nint texturePixels;
        int texturePitch;
        Check(SDL_LockTexture(_texture, rect: null, pixels: &texturePixels, pitch: &texturePitch));
        try
        {
            // A pitch shorter than the row, or not a multiple of 4, skips this frame. The
            // unlock still runs, and the skip is logged once.
            if (RejectLockedPitch(texturePitch, width: _width))
            {
                return;
            }

            Rgb555Expansion.ExpandFrame(
                source: backSurface.Data,
                sourceIndex: backSurface.DataIndex,
                sourcePitch: backSurface.Pitch,
                width: _width,
                height: _height,
                destinationPixels: (byte*)texturePixels,
                destinationPitch: texturePitch);
        }
        finally
        {
            SDL_UnlockTexture(_texture);
        }

        // A fault border leaves the draw color red. The next clear has to start from black, or the
        // whole frame is red. The back surface is already copied, so the border stays off it.
        if (InputFault.StateUnknown)
        {
            Check(SDL_SetRenderDrawColor(_renderer, r: 0, g: 0, b: 0, a: 255));
        }

        // OpenGL under X11 learns a new window size at a buffer swap. The scale, the stored size and full
        // screen change the window before the first swap, and the first picture lands cut in a buffer of the
        // old size. One swap of a black frame before it gives this picture the real size.
        if (!_hasPresented)
        {
            _hasPresented = true;
            if (SDL_GetCurrentVideoDriver() == "x11")
            {
                Check(SDL_RenderClear(_renderer));
                Check(SDL_RenderPresent(_renderer));
            }
        }

        Check(SDL_RenderClear(_renderer));
        DisplayViewport viewport = ViewportOn(ReadGlass());
        if (!TextInputShown)
        {
            _view.Lower();
        }

        (float left, float top, float width, float height) = _view.Place(viewport);
        SDL_FRect destination = new() { x = left, y = top, w = width, h = height };
        // A magnified pixel is rarely a whole number of output pixels wide.
        Check(SDL_SetTextureScaleMode(_texture, scaleMode: _view.Zoom == 1 ? SDL_ScaleMode.SDL_SCALEMODE_NEAREST : SDL_ScaleMode.SDL_SCALEMODE_PIXELART));
        Check(SDL_RenderTexture(_renderer, _texture, srcrect: null, dstrect: &destination));
        DrawFaultBorder();
        BeforePresentForTests?.Invoke();
        Check(SDL_RenderPresent(_renderer));
    }

    // One pixel of the current render target, through SDL_RenderReadPixels. Null means this renderer declined the read.
    internal (byte Red, byte Green, byte Blue)? ReadRenderPixel(int x, int y)
    {
        OnThread();
        SDL_Rect rectangle = new() { x = x, y = y, w = 1, h = 1 };
        SDL_Surface* surface = SDL_RenderReadPixels(_renderer, rect: &rectangle);
        if (surface is null)
        {
            return null;
        }

        try
        {
            // The icon path stores bytes R, G, B, A under ABGR8888. Convert so the corner read uses that order.
            SDL_Surface* converted = SDL_ConvertSurface(surface, format: SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
            if (converted is null || converted->w < 1 || converted->h < 1 || converted->pixels == IntPtr.Zero || converted->pitch < 4)
            {
                if (converted is not null)
                {
                    SDL_DestroySurface(converted);
                }

                return null;
            }

            try
            {
                byte* pixel = (byte*)converted->pixels;
                return (pixel[0], pixel[1], pixel[2]);
            }
            finally
            {
                SDL_DestroySurface(converted);
            }
        }
        finally
        {
            SDL_DestroySurface(surface);
        }
    }

    // Two pixels, red, half a second on and half a second off, from the first ignored exception
    // until the process ends. Drawn on the renderer after the texture, so a captured frame does
    // not include it. A failure here is logged once and the frame still presents.
    private void DrawFaultBorder()
    {
        if (!InputFault.StateUnknown || SDL_GetTicksNS() / 500_000_000 % 2 != 0)
        {
            return;
        }

        try
        {
            int outputWidth;
            int outputHeight;
            Check(SDL_GetCurrentRenderOutputSize(_renderer, w: &outputWidth, h: &outputHeight));
            if (outputWidth < 2 || outputHeight < 2)
            {
                return;
            }

            Check(SDL_SetRenderDrawColor(_renderer, r: 255, g: 0, b: 0, a: 255));
            const int thickness = 2;
            SDL_FRect top = new() { x = 0, y = 0, w = outputWidth, h = thickness };
            SDL_FRect bottom = new() { x = 0, y = outputHeight - thickness, w = outputWidth, h = thickness };
            SDL_FRect left = new() { x = 0, y = 0, w = thickness, h = outputHeight };
            SDL_FRect right = new() { x = outputWidth - thickness, y = 0, w = thickness, h = outputHeight };
            Check(SDL_RenderFillRect(_renderer, rect: &top));
            Check(SDL_RenderFillRect(_renderer, rect: &bottom));
            Check(SDL_RenderFillRect(_renderer, rect: &left));
            Check(SDL_RenderFillRect(_renderer, rect: &right));
        }
        catch (Exception error)
        {
            if (_reportedBorder)
            {
                return;
            }

            _reportedBorder = true;
            HostLog.HostError(RtlHost.Logger, error: error, location: "SdlDisplayHost.FaultBorder");
        }
    }

    public void CallInputHandler(Action handler) => CallHandler(handler);

    public bool TextInputShown => IsMobile && SDL_TextInputActive(_window);

    public void ShowTextInput(int top, int bottom)
    {
        OnThread();
        if (!IsMobile)
        {
            return;
        }

        // The player may have closed the keyboard, which SDL does not always hear of. A new start shows it again.
        Check(SDL_StopTextInput(_window));
        _view.Follow(Viewport);
        if (OperatingSystem.IsIOS())
        {
            // SDL knows the height of this keyboard and moves its view up when it covers the field.
            (float left, float upper) = ToWindow(0, _view.GlassRow(top, Viewport));
            (float right, float lower) = ToWindow(Viewport.OutputWidth, _view.GlassRow(bottom, Viewport));
            SDL_Rect area = new() { x = (int)left, y = (int)upper, w = (int)(right - left), h = (int)(lower - upper) };
            Check(SDL_SetTextInputArea(_window, rect: &area, cursor: 0));
        }

        SDL_PropertiesID properties = SDL_CreateProperties();
        try
        {
            _ = SDL_SetBooleanProperty(properties, name: SDL_PROP_TEXTINPUT_AUTOCORRECT_BOOLEAN, value: false);
            _ = SDL_SetBooleanProperty(properties, name: SDL_PROP_TEXTINPUT_MULTILINE_BOOLEAN, value: false);
            Check(SDL_StartTextInputWithProperties(_window, props: properties));
        }
        finally
        {
            SDL_DestroyProperties(properties);
        }

        if (!OperatingSystem.IsIOS())
        {
            _view.LiftAbove(top, bottom, Viewport);
        }
    }

    public void HideTextInput()
    {
        OnThread();
        if (TextInputShown)
        {
            Check(SDL_StopTextInput(_window));
        }
    }

    private void ApplyPinch(IDisplayEvents sink)
    {
        _view.Follow(Viewport);
        _view.Apply(Viewport);
        (int panX, int panY) = _view.TakePan();
        if (panX != 0 || panY != 0)
        {
            CallHandler(() => sink.Pan(panX, panY));
        }
    }

    /// <summary>
    /// Magnifies the picture about a place, as two fingers on the glass do. This is for a pinch on a trackpad.
    /// The part of iOS calls it from a recognizer of its own. While a finger is on the glass or a button is
    /// held it does nothing. Its place belongs to the real window, so it also does nothing while the event of another size
    /// waits in the queue. <see cref="EndMagnify"/> follows when the pinch ends.
    /// </summary>
    /// <param name="factor">How much larger the picture gets by this step. It is below 1 for a smaller picture.</param>
    /// <param name="x">The place that stays where it is, in pixels of the output.</param>
    /// <param name="y">The row of that place.</param>
    public void Magnify(float factor, float x, float y)
    {
        OnThread();
        if (ReadGlass() == _glass)
        {
            MagnifyOnGlass(factor, x, y);
        }
    }

    private void MagnifyOnGlass(float factor, float x, float y)
    {
        if (factor > 0 && float.IsFinite(factor) && !_view.HasFingers && _input.ButtonState == 0)
        {
            _view.Follow(Viewport);
            _view.Magnify(factor, x, y, Viewport);
        }
    }

    /// <summary>The pinch ended. A picture close to its whole size shows whole again.</summary>
    public void EndMagnify()
    {
        OnThread();
        _view.EndMagnify();
    }

    private void Pinch(SDL_EventType type, SDL_PinchFingerEvent pinch)
    {
        // macOS names no window.
        if (pinch.windowID != 0 && pinch.windowID != SDL_GetWindowID(_window))
        {
            return;
        }

        if (type == SDL_EVENT_PINCH_BEGIN)
        {
            _pinch.Begin(_view.HasFingers);
        }
        else if (type == SDL_EVENT_PINCH_UPDATE)
        {
            if (_pinch.Update(pinch.scale) is { } factor)
            {
                // A desktop gives no place, so the pointer is it.
                float x = pinch.focus_x, y = pinch.focus_y;
                if (x < 0 || y < 0)
                {
                    _ = SDL_GetMouseState(&x, &y);
                }

                (float glassX, float glassY) = ToGlass(x, y);
                MagnifyOnGlass(factor, glassX, glassY);
            }
        }
        else if (_pinch.End())
        {
            EndMagnify();
        }
    }

    private void Finger(SDL_EventType type, SDL_TouchFingerEvent fingerEvent, IDisplayEvents sink)
    {
        // A finger's place is a fraction of the window at the moment of the touch.
        (float glassX, float glassY) = (fingerEvent.x * _glass.OutputWidth, fingerEvent.y * _glass.OutputHeight);
        ulong finger = (ulong)fingerEvent.fingerID;
        ulong milliseconds = fingerEvent.timestamp / 1_000_000;
        bool isPen = fingerEvent.touchID == SDL_PEN_TOUCHID;
        if (type is SDL_EVENT_FINGER_UP or SDL_EVENT_FINGER_CANCELED)
        {
            CallHandler(() => _pen.FingerUp(finger, isPen));
        }

        if (type == SDL_EVENT_FINGER_DOWN)
        {
            CallHandler(() => _pen.FingerDown(finger, isPen, sink));
            if (_view.Down(finger, glassX, glassY, mayPinch: _touch.CanYield))
            {
                CallHandler(() => _touch.Yield(Viewport, sink));
                return;
            }
        }
        else if (type == SDL_EVENT_FINGER_MOTION)
        {
            if (_view.Move(finger, glassX, glassY))
            {
                return;
            }
        }
        else
        {
            ApplyPinch(sink);
            if (_view.Up(finger))
            {
                return;
            }
        }

        _touch.Magnification = _view.Zoom;
        (float x, float y) = _view.ToImage(glassX, glassY);
        CallHandler(() =>
        {
            if (type == SDL_EVENT_FINGER_DOWN)
            {
                _touch.Down(finger, milliseconds, x, y, Viewport, sink);
            }
            else if (type == SDL_EVENT_FINGER_MOTION)
            {
                _touch.Move(finger, x, y, Viewport, sink);
            }
            else if (type == SDL_EVENT_FINGER_UP)
            {
                _touch.Up(finger, milliseconds, Viewport, sink);
            }
            else
            {
                _touch.Cancel(finger, milliseconds, Viewport, sink);
            }
        });
    }

    public void PumpEvents(IDisplayEvents sink)
    {
        OnThread();
        _events = sink;
        _reportedInputThisDrain = false;
        DrainPencilActions(sink, focusLost: FocusLossPending());
        SDL_Event sdlEvent;
        bool closeRequested = false;
        // A queued event is judged by its own time. A finger still down after the drain is judged by the present time.
        CallHandler(() => _touch.ReleasePendingTap(SDL_GetTicksNS() / 1_000_000, sink));
        while (SDL_PollEvent(&sdlEvent))
        {
            if (sdlEvent.common.timestamp == 0)
            {
                // SDL_PushEvent adds the time, and SDL_PeepEvents does not. Every kind of event has it at the same place.
                sdlEvent.common.timestamp = SDL_GetTicksNS();
            }

            ulong queuedMilliseconds = sdlEvent.common.timestamp / 1_000_000;
            _view.Follow(Viewport);
            CallHandler(() => _touch.SettleHold(queuedMilliseconds, Viewport, sink));
            SDL_EventType type = (SDL_EventType)sdlEvent.type;
            if (type == SDL_EVENT_QUIT)
            {
                if (!closeRequested)
                {
                    closeRequested = true;
                    if (CallClose(sink.CloseRequested))
                    {
                        IsClosed = true;
                    }
                }

                continue;
            }
            if (type is >= SDL_EVENT_WINDOW_FIRST and <= SDL_EVENT_WINDOW_LAST && sdlEvent.window.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type is SDL_EVENT_KEY_DOWN or SDL_EVENT_KEY_UP && sdlEvent.key.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type == SDL_EVENT_TEXT_INPUT && sdlEvent.text.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type == SDL_EVENT_MOUSE_MOTION && sdlEvent.motion.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type is SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EVENT_MOUSE_BUTTON_UP && sdlEvent.button.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type == SDL_EVENT_MOUSE_WHEEL && sdlEvent.wheel.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            if (type is >= SDL_EVENT_PEN_FIRST and <= SDL_EVENT_PEN_LAST && sdlEvent.pmotion.windowID != SDL_GetWindowID(_window))
            {
                continue;
            }

            switch (type)
            {
                case SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                    if (!closeRequested)
                    {
                        closeRequested = true;
                        if (CallClose(sink.CloseRequested))
                        {
                            IsClosed = true;
                        }
                    }

                    break;
                case SDL_EVENT_WINDOW_FOCUS_GAINED:
                    if (!IsMobile)
                    {
                        Check(SDL_StartTextInput(_window));
                    }

                    CallHandler(() => sink.FocusChanged(true));
                    break;
                case SDL_EVENT_WINDOW_FOCUS_LOST:
                    Check(SDL_StopTextInput(_window));
                    _pendingPencil.Clear();
                    CallHandler(() => _pen.Cancel(queuedMilliseconds, Viewport, sink));
                    CallHandler(() => _input.Leave(sink));
                    CallHandler(() => _input.ReleaseButtons(sink));
                    _input.Reset();
                    _touch.Reset();
                    _wheel.Reset();
                    _ = _pinch.End();
                    _view.ReleaseFingers();
                    ShowSystemCursor(true);
                    CallHandler(() => sink.FocusChanged(false));
                    break;
                case SDL_EVENT_WINDOW_MOUSE_LEAVE:
                    CallHandler(() => _pen.HoverEnd(sink));
                    CallHandler(() => _input.Leave(sink));
                    ShowSystemCursor(true);
                    break;
                case SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                    // Every resize that changes the pixels comes here, a change of pixel density too. SDL keeps only
                    // the newest of these events in its queue, so the real size is the size of this event.
                    WindowSizeChanged(queuedMilliseconds, sink);
                    break;
                case SDL_EVENT_MOUSE_REMOVED:
                    if (!(HasMouseForTests ?? SDL_HasMouse()))
                    {
                        _input.MouseRemoved();
                        if (IsMobile)
                        {
                            CallHandler(() => _input.Leave(sink));
                            _touch.MouseRemoved();
                        }
                    }

                    break;
                case SDL_EVENT_MOUSE_MOTION:
                    uint motionState = (uint)sdlEvent.motion.state;
                    if (sdlEvent.motion.which == SDL_PEN_MOUSEID && motionState == 0)
                    {
                        break;
                    }

                    MouseUsed(sdlEvent.motion.which, sink);
                    _input.SetModifiers((int)SDL_GetModState());
                    (float x, float y) = ToOutput(sdlEvent.motion.x, sdlEvent.motion.y);
                    CallHandler(() => _input.Motion(x, y, state: motionState, Viewport, sink));
                    ShowSystemCursor(!Viewport.Map(x, y).Inside);
                    break;
                case SDL_EVENT_MOUSE_BUTTON_DOWN:
                case SDL_EVENT_MOUSE_BUTTON_UP:
                    MouseUsed(sdlEvent.button.which, sink);
                    _input.SetModifiers((int)SDL_GetModState());
                    (float pressX, float pressY) = ToOutput(sdlEvent.button.x, sdlEvent.button.y);
                    byte button = sdlEvent.button.button;
                    bool down = type == SDL_EVENT_MOUSE_BUTTON_DOWN;
                    ulong milliseconds = sdlEvent.button.timestamp / 1_000_000;
                    CallHandler(() => _input.Button(button, down: down, milliseconds: milliseconds, pressX, pressY, Viewport, sink));
                    break;
                case SDL_EVENT_MOUSE_WHEEL:
                    MouseUsed(sdlEvent.wheel.which, sink);
                    _input.SetModifiers((int)SDL_GetModState());
                    (float wheelX, float wheelY) = ToOutput(sdlEvent.wheel.mouse_x, sdlEvent.wheel.mouse_y);
                    WheelTurn turn = new(sdlEvent.wheel.x, sdlEvent.wheel.y, wheelX, wheelY, Milliseconds: _wheelUnit.Milliseconds(sdlEvent.wheel.timestamp));
                    CallHandler(() => _wheel.Turn(turn, pixelsPerPoint: PixelsPerPoint, Viewport, sink));
                    break;
                case SDL_EVENT_KEY_DOWN:
                case SDL_EVENT_KEY_UP:
                    int key = (int)sdlEvent.key.key;
                    int scancode = (int)sdlEvent.key.scancode;
                    int modifiers = (int)sdlEvent.key.mod;
                    bool keyDown = type == SDL_EVENT_KEY_DOWN;
                    bool repeat = sdlEvent.key.repeat;
                    CallHandler(() => _input.Key(key, scancode: scancode, keyModifiers: modifiers, down: keyDown, repeat: repeat, sink));
                    break;
                case SDL_EVENT_TEXT_INPUT:
                    string text = Marshal.PtrToStringUTF8((nint)sdlEvent.text.text) ?? "";
                    CallHandler(() => InputMapper.Text(text, sink));
                    break;
                case SDL_EVENT_RENDER_TARGETS_RESET:
                case SDL_EVENT_RENDER_DEVICE_RESET:
                    CreateTexture();
                    break;
                case SDL_EVENT_FIRST:
                    break;
                case SDL_EVENT_QUIT:
                    break;
                case SDL_EVENT_TERMINATING:
                    // SDL gives this event and the background events to WatchEvent and does not queue them.
                    break;
                case SDL_EVENT_LOW_MEMORY:
                    break;
                case SDL_EVENT_WILL_ENTER_BACKGROUND:
                    break;
                case SDL_EVENT_DID_ENTER_BACKGROUND:
                    break;
                case SDL_EVENT_WILL_ENTER_FOREGROUND:
                    break;
                case SDL_EVENT_DID_ENTER_FOREGROUND:
                    break;
                case SDL_EVENT_LOCALE_CHANGED:
                    break;
                case SDL_EVENT_SYSTEM_THEME_CHANGED:
                    break;
                case SDL_EVENT_DISPLAY_ORIENTATION:
                    // Orientation changes the desktop that full screen reads.
                    CallHandler(() => _pen.DisplayChanged(queuedMilliseconds, Viewport, sink));
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_DISPLAY_ADDED:
                    break;
                case SDL_EVENT_DISPLAY_REMOVED:
                    break;
                case SDL_EVENT_DISPLAY_MOVED:
                    break;
                case SDL_EVENT_DISPLAY_DESKTOP_MODE_CHANGED:
                    // The desktop mode changed. Full screen and the video list read the new output.
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_DISPLAY_CURRENT_MODE_CHANGED:
                    break;
                case SDL_EVENT_DISPLAY_CONTENT_SCALE_CHANGED:
                    // Pixel density changes the desktop size that full screen reads.
                    CallHandler(() => _pen.DisplayChanged(queuedMilliseconds, Viewport, sink));
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_DISPLAY_USABLE_BOUNDS_CHANGED:
                    break;
                case SDL_EVENT_WINDOW_SHOWN:
                    break;
                case SDL_EVENT_WINDOW_HIDDEN:
                    break;
                case SDL_EVENT_WINDOW_EXPOSED:
                    break;
                case SDL_EVENT_WINDOW_MOVED:
                    break;
                case SDL_EVENT_WINDOW_RESIZED:
                    break;
                case SDL_EVENT_WINDOW_METAL_VIEW_RESIZED:
                    break;
                case SDL_EVENT_WINDOW_MINIMIZED:
                    break;
                case SDL_EVENT_WINDOW_MAXIMIZED:
                    break;
                case SDL_EVENT_WINDOW_RESTORED:
                    break;
                case SDL_EVENT_WINDOW_MOUSE_ENTER:
                    break;
                case SDL_EVENT_WINDOW_HIT_TEST:
                    break;
                case SDL_EVENT_WINDOW_ICCPROF_CHANGED:
                    break;
                case SDL_EVENT_WINDOW_DISPLAY_CHANGED:
                    // The window moved onto another display. Full screen reads that output.
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED:
                    // The window's display density changed. Full screen reads the real output again.
                    _glass = _glass with { DisplayScale = ReadGlass().DisplayScale };
                    CallHandler(() => _pen.DisplayChanged(queuedMilliseconds, Viewport, sink));
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_WINDOW_SAFE_AREA_CHANGED:
                    break;
                case SDL_EVENT_WINDOW_OCCLUDED:
                    break;
                case SDL_EVENT_WINDOW_ENTER_FULLSCREEN:
                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_WINDOW_LEAVE_FULLSCREEN:
                    if (_stateBeforeFullscreen is { } state)
                    {
                        _stateBeforeFullscreen = null;
                        RestoreWindowState(state);
                    }

                    CallHandler(sink.DesktopChanged);
                    break;
                case SDL_EVENT_WINDOW_DESTROYED:
                    break;
                case SDL_EVENT_WINDOW_HDR_STATE_CHANGED:
                    break;
                case SDL_EVENT_WINDOW_SETTINGS_CHANGED:
                    break;
                case SDL_EVENT_TEXT_EDITING:
                    break;
                case SDL_EVENT_KEYMAP_CHANGED:
                    break;
                case SDL_EVENT_KEYBOARD_ADDED:
                    break;
                case SDL_EVENT_KEYBOARD_REMOVED:
                    break;
                case SDL_EVENT_TEXT_EDITING_CANDIDATES:
                    break;
                case SDL_EVENT_SCREEN_KEYBOARD_SHOWN:
                    break;
                case SDL_EVENT_SCREEN_KEYBOARD_HIDDEN:
                    break;
                case SDL_EVENT_MOUSE_ADDED:
                    break;
                case SDL_EVENT_JOYSTICK_AXIS_MOTION:
                    break;
                case SDL_EVENT_JOYSTICK_BALL_MOTION:
                    break;
                case SDL_EVENT_JOYSTICK_HAT_MOTION:
                    break;
                case SDL_EVENT_JOYSTICK_BUTTON_DOWN:
                    break;
                case SDL_EVENT_JOYSTICK_BUTTON_UP:
                    break;
                case SDL_EVENT_JOYSTICK_ADDED:
                    break;
                case SDL_EVENT_JOYSTICK_REMOVED:
                    break;
                case SDL_EVENT_JOYSTICK_BATTERY_UPDATED:
                    break;
                case SDL_EVENT_JOYSTICK_UPDATE_COMPLETE:
                    break;
                case SDL_EVENT_GAMEPAD_AXIS_MOTION:
                    break;
                case SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                    break;
                case SDL_EVENT_GAMEPAD_BUTTON_UP:
                    break;
                case SDL_EVENT_GAMEPAD_ADDED:
                    break;
                case SDL_EVENT_GAMEPAD_REMOVED:
                    break;
                case SDL_EVENT_GAMEPAD_REMAPPED:
                    break;
                case SDL_EVENT_GAMEPAD_TOUCHPAD_DOWN:
                    break;
                case SDL_EVENT_GAMEPAD_TOUCHPAD_MOTION:
                    break;
                case SDL_EVENT_GAMEPAD_TOUCHPAD_UP:
                    break;
                case SDL_EVENT_GAMEPAD_SENSOR_UPDATE:
                    break;
                case SDL_EVENT_GAMEPAD_UPDATE_COMPLETE:
                    break;
                case SDL_EVENT_GAMEPAD_STEAM_HANDLE_UPDATED:
                    break;
                case SDL_EVENT_GAMEPAD_CAPSENSE_TOUCH:
                    break;
                case SDL_EVENT_GAMEPAD_CAPSENSE_RELEASE:
                    break;
                case SDL_EVENT_FINGER_DOWN:
                case SDL_EVENT_FINGER_UP:
                case SDL_EVENT_FINGER_MOTION:
                case SDL_EVENT_FINGER_CANCELED:
                    Finger(type, fingerEvent: sdlEvent.tfinger, sink);
                    break;
                case SDL_EVENT_PINCH_BEGIN:
                case SDL_EVENT_PINCH_UPDATE:
                case SDL_EVENT_PINCH_END:
                    Pinch(type, sdlEvent.pinch);
                    break;
                case SDL_EVENT_CLIPBOARD_UPDATE:
                    break;
                case SDL_EVENT_DROP_FILE:
                    // SDL reports a drop on the window this way, and on macOS also a file that the system opens with the game.
                    string file = DroppedFile(sdlEvent);
                    CallHandler(() => sink.OpenFile(file));
                    break;
                case SDL_EVENT_DROP_TEXT:
                    break;
                case SDL_EVENT_DROP_BEGIN:
                    break;
                case SDL_EVENT_DROP_COMPLETE:
                    break;
                case SDL_EVENT_DROP_POSITION:
                    break;
                case SDL_EVENT_AUDIO_DEVICE_ADDED:
                    break;
                case SDL_EVENT_AUDIO_DEVICE_REMOVED:
                    break;
                case SDL_EVENT_AUDIO_DEVICE_FORMAT_CHANGED:
                    break;
                case SDL_EVENT_SENSOR_UPDATE:
                    break;
                case SDL_EVENT_PEN_PROXIMITY_IN:
                    _ = _pen.AdmitPen((uint)sdlEvent.pproximity.which, milliseconds: queuedMilliseconds, Viewport, sink);
                    break;
                case SDL_EVENT_PEN_PROXIMITY_OUT:
                    if (_pen.AdmitPen((uint)sdlEvent.pproximity.which, milliseconds: queuedMilliseconds, Viewport, sink))
                    {
                        CallHandler(() => _pen.Away(queuedMilliseconds, Viewport, sink));
                    }

                    break;
                case SDL_EVENT_PEN_DOWN:
                case SDL_EVENT_PEN_UP:
                    if (!_pen.AdmitPen((uint)sdlEvent.ptouch.which, milliseconds: queuedMilliseconds, Viewport, sink, tipContact: type == SDL_EVENT_PEN_DOWN))
                    {
                        break;
                    }

                    if (type == SDL_EVENT_PEN_DOWN)
                    {
                        _lastPenUpId = 0;
                        _lastPenUpTimestamp = 0;
                    }
                    else
                    {
                        _lastPenUpId = sdlEvent.ptouch.which;
                        _lastPenUpTimestamp = sdlEvent.ptouch.timestamp;
                    }

                    (float tipX, float tipY) = ToOutput(sdlEvent.ptouch.x, sdlEvent.ptouch.y);
                    bool tipDown = type == SDL_EVENT_PEN_DOWN;
                    CallHandler(() => _pen.Tip(tipDown, tipX, tipY, Viewport, sink));
                    break;
                case SDL_EVENT_PEN_BUTTON_DOWN:
                    break;
                case SDL_EVENT_PEN_BUTTON_UP:
                    break;
                case SDL_EVENT_PEN_MOTION:
                    if (!_pen.AdmitPen((uint)sdlEvent.pmotion.which, milliseconds: queuedMilliseconds, Viewport, sink))
                    {
                        break;
                    }

                    if (_lastPenUpTimestamp != 0 && sdlEvent.pmotion.which == _lastPenUpId && sdlEvent.pmotion.timestamp == _lastPenUpTimestamp)
                    {
                        _lastPenUpId = 0;
                        _lastPenUpTimestamp = 0;
                        break;
                    }

                    (float penX, float penY) = ToOutput(sdlEvent.pmotion.x, sdlEvent.pmotion.y);
                    bool penDown = (sdlEvent.pmotion.pen_state & SDL_PenInputFlags.SDL_PEN_INPUT_DOWN) != 0;
                    CallHandler(() => _pen.Motion(penDown, penX, penY, Viewport, sink));
                    break;
                case SDL_EVENT_PEN_AXIS:
                    break;
                case SDL_EVENT_CAMERA_DEVICE_ADDED:
                    break;
                case SDL_EVENT_CAMERA_DEVICE_REMOVED:
                    break;
                case SDL_EVENT_CAMERA_DEVICE_APPROVED:
                    break;
                case SDL_EVENT_CAMERA_DEVICE_DENIED:
                    break;
                case SDL_EVENT_NOTIFICATION_ACTION_INVOKED:
                    break;
                case SDL_EVENT_RENDER_DEVICE_LOST:
                    break;
                case SDL_EVENT_PRIVATE0:
                    break;
                case SDL_EVENT_PRIVATE1:
                    break;
                case SDL_EVENT_PRIVATE2:
                    break;
                case SDL_EVENT_PRIVATE3:
                    break;
                case SDL_EVENT_POLL_SENTINEL:
                    break;
                case SDL_EVENT_USER:
                    break;
                case SDL_EVENT_LAST:
                    break;
                case SDL_EVENT_ENUM_PADDING:
                    break;
                default:
                    break;
            }
        }

        CatchUpWithWindow(sink);
        CallHandler(() => _touch.SettleHold(SDL_GetTicksNS() / 1_000_000, Viewport, sink));
        ApplyPinch(sink);
    }

    // A pumped handler goes through here. The playable host sets ReportInputExceptions. A test
    // window leaves it false, so a defect still fails the run. A new sink call uses this.
    private void CallHandler(Action handler)
    {
        if (!ReportInputExceptions)
        {
            handler();
            return;
        }

        try
        {
            handler();
        }
        catch (Exception error)
        {
            NoteReported(error);
        }
    }

    private bool CallClose(Func<bool> close)
    {
        if (!ReportInputExceptions)
        {
            return close();
        }

        try
        {
            return close();
        }
        catch (Exception error)
        {
            NoteReported(error);
            return false;
        }
    }

    // A phone stops the process in the background, often before the next pump. SDL therefore calls the
    // watches in place of the queue for these events. SDL sends them from the thread that pumps, so the
    // game is inside a call into SDL here and never in the middle of a write to the settings. An event
    // from another thread has no such promise, so nothing is saved for it and the log says so.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static SDLBool WatchEvent(nint user, SDL_Event* sdlEvent)
    {
        if ((SDL_EventType)sdlEvent->type is SDL_EVENT_DID_ENTER_BACKGROUND or SDL_EVENT_TERMINATING
            && GCHandle.FromIntPtr(user).Target is SdlDisplayHost host)
        {
            if (host._thread == Environment.CurrentManagedThreadId)
            {
                try
                {
                    host.Suspending?.Invoke();
                }
                catch (Exception error)
                {
                    // No message box: the player is not looking, and an exception cannot cross SDL.
                    LogOnly(error, location: "SdlDisplayHost.Suspending");
                }
            }
            else
            {
                HostLog.Warning(RtlHost.Logger, text: $"SDL: the settings were not saved, because {(SDL_EventType)sdlEvent->type} came from a thread other than the window thread.");
            }
        }

        // SDL ignores the answer of a watch.
        return true;
    }

    private static void LogOnly(Exception error, string location)
    {
        try
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: location);
        }
        catch (Exception logError)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: logError);
        }
    }

    // One pump drain writes one postmortem and shows one message. A later throw in that drain keeps the mark and logs.
    private void NoteReported(Exception error)
    {
        if (_reportedInputThisDrain)
        {
            LogOnly(error, location: "SdlDisplayHost.Input");
            return;
        }

        _reportedInputThisDrain = true;
        InputFault.NoteIgnored(error);
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        if (_thread != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("Dispose belongs to the window thread.");
        }

        if (_watchHandle.IsAllocated)
        {
            SDL_RemoveEventWatch(&WatchEvent, userdata: GCHandle.ToIntPtr(_watchHandle));
            _watchHandle.Free();
        }

        if (_texture is not null)
        {
            SDL_DestroyTexture(_texture);
        }

        if (_renderer is not null)
        {
            SDL_DestroyRenderer(_renderer);
        }

        if (_window is not null)
        {
            SDL_DestroyWindow(_window);
        }

        SDL_Quit();
        IconAcceptedForTests = null;
        FailIconLoadForTests = false;
        TouchIsPhoneForTests = null;
        HasMouseForTests = null;
        _window = null;
        _renderer = null;
        _texture = null;
        IsDisposed = true;
        _ = Interlocked.Exchange(ref s_owned, value: 0);
    }
}

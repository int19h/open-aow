using Aow.Formats;
using Aow.Rtl;
using Aow.Rtl.Host;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform.Import;

/// <summary>
/// The window that asks for the game files before the game opens its own one. SDL draws it with its small font
/// (<see cref="ImportLayout"/>). The mouse, a finger and the keyboard work its buttons.
/// </summary>
internal sealed unsafe class DesktopImportScreen : IDisposable
{
    private const int WaitMilliseconds = 50;

    // A letter of 8 points is small on a screen without a scale, so the picture starts at twice its size.
    private const int BaseZoom = 2;

    // Room below the buttons for a message that comes later.
    private const int SpareHeight = 72;

    private readonly float? _displayScale;
    private SDL_Window* _window;
    private ImportAction? _pressed;
    private float _pointerX = -1;
    private float _pointerY = -1;
    private int _fittedHeight;
    private int _smallestHeight;
    private string _windowTitle = "OpenAoW";
    private bool _isClosed;
    private string? _openedFile;

    /// <param name="files">Where the choice goes.</param>
    /// <param name="ask">Why the screen opens.</param>
    /// <param name="dialogs">The dialogs, or null for those of the system.</param>
    /// <param name="displayScale">The scale of the display, or null for the one that the system reports.</param>
    public DesktopImportScreen(DesktopGameFiles files, DesktopStart.Ask ask, IFileDialogs? dialogs = null, float? displayScale = null)
    {
        _displayScale = displayScale;
        SdlTestStartGuard.Guard?.Invoke(SdlSubsystemStart.Video);
        SdlApplication.Apply();
        // Real pixels on a scaled Windows desktop, as for the window of the game. SDL reads it at its first start.
        _ = SDL_SetHint("SDL_WINDOWS_DPI_AWARENESS", "permonitorv2");
        if (!SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            // A terminal without a display gets the answer that names the option.
            throw new ArgumentException(ask.IsWaiting ? ImportScreenText.ImportRuns : ConfiguredPaths.MissingGameRootOptionMessage, innerException: Error());
        }

        try
        {
            _window = SDL_CreateWindow(_windowTitle, w: ImportLayout.PreferredWidth, h: ImportLayout.PreferredWidth / 2, flags: SDL_WindowFlags.SDL_WINDOW_RESIZABLE | SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY | SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            if (_window is null)
            {
                throw Error();
            }

            SdlDisplayHost.ApplyWindowIcon(_window);
            Renderer = SDL_CreateRenderer(_window, name: (byte*)null);
            if (Renderer is null)
            {
                throw Error();
            }

            Model = new DesktopImportModel(files, ask, dialogs: dialogs ?? new SdlFileDialogs(_window));
            Layout = new ImportLayout(Model, width: ImportLayout.PreferredWidth);
            FitWindow();
            _ = SDL_SetWindowPosition(_window, x: (int)SDL_WINDOWPOS_CENTERED, y: (int)SDL_WINDOWPOS_CENTERED);
            Draw();
            _ = SDL_RenderPresent(Renderer);
            _ = SDL_ShowWindow(_window);
        }
        catch
        {
            DisposeWindow();
            throw;
        }
    }

    internal SDL_Renderer* Renderer { get; private set; }

    internal ImportLayout Layout { get; private set; }

    internal DesktopImportModel Model { get; }

    /// <summary>The pixels of one point of the layout.</summary>
    internal int Zoom { get; private set; } = 1;

    /// <summary>Shows the screen until the player chose the game files, and gives null when the player closed it.</summary>
    /// <param name="files">Where the choice goes.</param>
    /// <param name="ask">Why the screen opens.</param>
    /// <param name="frameLimit">The number of pictures after which it ends, 0 for no limit.</param>
    public static DesktopStart.Play? Run(DesktopGameFiles files, DesktopStart.Ask ask, int frameLimit)
    {
        using DesktopImportScreen screen = new(files, ask);
        return screen.Run(frameLimit);
    }

    internal DesktopStart.Play? Run(int frameLimit)
    {
        int frameCount = 0;
        while (!_isClosed && (frameLimit == 0 || frameCount < frameLimit))
        {
            SDL_Event sdlEvent;
            if (SDL_WaitEventTimeout(&sdlEvent, timeoutMS: WaitMilliseconds))
            {
                do
                {
                    Take(sdlEvent);
                }
                while (SDL_PollEvent(&sdlEvent));
            }

            Model.Update();
            if (Model.Chosen is { } play)
            {
                return play with { OpenedFile = _openedFile };
            }

            Draw();
            _ = SDL_RenderPresent(Renderer);
            frameCount++;
        }

        HostLog.Information(RtlHost.Logger, text: $"The screen for the game files closed after {frameCount} pictures without a choice");
        return null;
    }

    public void Dispose()
    {
        // An import that still runs ends first, and the player does not see that wait.
        _ = SDL_HideWindow(_window);
        Model.Dispose();
        DisposeWindow();
    }

    /// <summary>Draws the whole picture. The caller presents it.</summary>
    internal void Draw()
    {
        NamePlace();
        FitWindow();
        int width, height;
        _ = SDL_GetWindowSizeInPixels(_window, w: &width, h: &height);
        int zoom = PreferredZoom();
        do
        {
            Zoom = zoom;
            Layout = new ImportLayout(Model, width: width / zoom);
            zoom--;
        }
        while (zoom > 0 && Layout.Height * Zoom > height);

        SetColor(0x18_18_1C);
        _ = SDL_SetRenderScale(Renderer, scaleX: 1, scaleY: 1);
        _ = SDL_RenderClear(Renderer);
        foreach (ImportRow row in Layout.Rows)
        {
            SetColor(row.Kind switch { ImportRowKind.Title => 0xFF_FF_FF, ImportRowKind.Message => 0xFF_A8_30, ImportRowKind.Text or _ => 0xC8_C8_C8 });
            DrawText(row.Text, row.X, row.Y, letterScale: row.Kind == ImportRowKind.Title ? 2 : 1);
        }

        if (Layout.Progress is { } progress)
        {
            SetColor(0x40_40_48);
            Fill(progress);
            SetColor(0x4C_8C_D8);
            Fill(progress with { Width = (int)(progress.Width * (Model.Progress ?? 0)) });
        }

        foreach (ImportButton button in Layout.Buttons)
        {
            DrawButton(button);
        }
    }

    /// <summary>Takes one event of SDL.</summary>
    internal void Take(SDL_Event sdlEvent)
    {
        SDL_EventType type = (SDL_EventType)sdlEvent.type;
        if (type is SDL_EventType.SDL_EVENT_QUIT or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED)
        {
            _isClosed = true;
        }
        else if (type == SDL_EventType.SDL_EVENT_DROP_FILE)
        {
            // A save or a map waits for the game. The last one wins.
            string file = SdlDisplayHost.DroppedFile(sdlEvent);
            _openedFile = DocumentKind.ForExtension(Path.GetExtension(file)) is null ? _openedFile : file;
        }
        else if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION)
        {
            MovePointer(sdlEvent.motion.x, sdlEvent.motion.y);
        }
        else if (type is SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP && sdlEvent.button.button == SDL_BUTTON_LEFT)
        {
            MovePointer(sdlEvent.button.x, sdlEvent.button.y);
            ImportAction? pointed = Pointed();
            if (type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN)
            {
                _pressed = pointed;
                return;
            }

            // A click starts and ends on one button.
            if (pointed is { } action && action == _pressed)
            {
                Model.Press(action);
            }

            _pressed = null;
        }
        else if (type == SDL_EventType.SDL_EVENT_KEY_DOWN && !sdlEvent.key.repeat)
        {
            TakeKey(sdlEvent.key);
        }
    }

    private void TakeKey(SDL_KeyboardEvent key)
    {
        if (key.key is SDL_Keycode.SDLK_RIGHT or SDL_Keycode.SDLK_DOWN || (key.key == SDL_Keycode.SDLK_TAB && (key.mod & SDL_Keymod.SDL_KMOD_SHIFT) == 0))
        {
            Model.MoveFocus(1);
        }
        else if (key.key is SDL_Keycode.SDLK_LEFT or SDL_Keycode.SDLK_UP or SDL_Keycode.SDLK_TAB)
        {
            Model.MoveFocus(-1);
        }
        else if (key.key is SDL_Keycode.SDLK_RETURN or SDL_Keycode.SDLK_KP_ENTER or SDL_Keycode.SDLK_SPACE)
        {
            Model.Press(Model.Focused);
        }
        else if (key.key == SDL_Keycode.SDLK_ESCAPE)
        {
            // It cancels an import, and without one it closes the screen.
            _isClosed |= Model.Progress is null;
            Model.Press(ImportAction.Cancel);
        }
    }

    // The window has the height that its text needs, up to the height of the desktop. The player can change the size.
    private void FitWindow()
    {
        LimitWindow();
        int zoom = PreferredZoom();
        int height = new ImportLayout(Model, width: ImportLayout.PreferredWidth).Height * zoom;
        if (height <= _fittedHeight)
        {
            return;
        }

        int width = ImportLayout.PreferredWidth * zoom;
        height += _fittedHeight == 0 ? SpareHeight * zoom : 0;
        _fittedHeight = height;
        float density = Density();
        int currentWidth, currentHeight;
        _ = SDL_GetWindowSizeInPixels(_window, w: &currentWidth, h: &currentHeight);
        if (Layout.Rows.Count != 0 && (currentHeight >= height || (SDL_GetWindowFlags(_window) & (SDL_WindowFlags.SDL_WINDOW_MAXIMIZED | SDL_WindowFlags.SDL_WINDOW_FULLSCREEN)) != 0))
        {
            return;
        }

        SDL_Rect usable;
        bool isKnown = SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(_window), rect: &usable);
        int pointWidth = (int)MathF.Ceiling(width / density), pointHeight = (int)MathF.Ceiling(height / density);
        _ = SDL_SetWindowSize(_window, w: isKnown ? Math.Min(pointWidth, usable.w) : pointWidth, h: isKnown ? Math.Min(pointHeight, usable.h * 9 / 10) : pointHeight);
        _ = SDL_SyncWindow(_window);
    }

    // No size of the window cuts a row or a button off. The smallest picture has one pixel for a point.
    private void LimitWindow()
    {
        int height = new ImportLayout(Model, width: ImportLayout.PreferredWidth).Height;
        if (height == _smallestHeight)
        {
            return;
        }

        _smallestHeight = height;
        float density = Density();
        _ = SDL_SetWindowMinimumSize(_window, min_w: (int)MathF.Ceiling(ImportLayout.PreferredWidth / density), min_h: (int)MathF.Ceiling(height / density));
        _ = SDL_SyncWindow(_window);
    }

    // The system draws the title with its own font, so a path has all its letters there.
    private void NamePlace()
    {
        string title = Model is { Message: not null, Place: { } place } && !ImportLayout.IsShown(place) ? $"OpenAoW: {place}" : "OpenAoW";
        if (title != _windowTitle)
        {
            _windowTitle = title;
            _ = SDL_SetWindowTitle(_window, title: title);
        }
    }

    private float Density() => SDL_GetWindowPixelDensity(_window) is > 0 and var density ? density : 1;

    private int PreferredZoom() => Math.Max(1, (int)MathF.Round(BaseZoom * (_displayScale ?? (SDL_GetWindowDisplayScale(_window) is > 0 and var scale ? scale : 1))));

    private void MovePointer(float x, float y)
    {
        float density = Density();
        _pointerX = x * density / Zoom;
        _pointerY = y * density / Zoom;
    }

    private ImportAction? Pointed()
    {
        foreach (ImportButton button in Layout.Buttons)
        {
            if (button.Area.Contains(_pointerX, _pointerY))
            {
                return button.Action;
            }
        }

        return null;
    }

    private void DrawButton(ImportButton button)
    {
        bool isEnabled = Model.IsEnabled;
        bool isPointed = isEnabled && button.Area.Contains(_pointerX, _pointerY);
        if (isEnabled && button.Action == Model.Focused)
        {
            SetColor(0xFF_FF_FF);
            Fill(new(button.Area.X - 2, button.Area.Y - 2, Width: button.Area.Width + 4, Height: button.Area.Height + 4));
        }

        SetColor(!isEnabled ? 0x30_30_36 : isPointed ? 0x3C_78_C0 : 0x2C_5C_98);
        Fill(button.Area);
        SetColor(isEnabled ? 0xFF_FF_FF : 0x80_80_80);
        DrawText(button.Text, x: button.Area.X + ((button.Area.Width - (button.Text.Length * ImportLayout.LetterSize)) / 2), y: button.Area.Y + ((button.Area.Height - ImportLayout.LetterSize) / 2), letterScale: 1);
    }

    private void DrawText(string text, int x, int y, int letterScale)
    {
        float scale = Zoom * letterScale;
        _ = SDL_SetRenderScale(Renderer, scaleX: scale, scaleY: scale);
        SmallFont.Draw(Renderer, text, x: (float)x / letterScale, y: (float)y / letterScale);
        _ = SDL_SetRenderScale(Renderer, scaleX: 1, scaleY: 1);
    }

    private void Fill(ImportArea area)
    {
        SDL_FRect rectangle = new() { x = area.X * Zoom, y = area.Y * Zoom, w = area.Width * Zoom, h = area.Height * Zoom };
        _ = SDL_RenderFillRect(Renderer, rect: &rectangle);
    }

    private void SetColor(int color)
        => _ = SDL_SetRenderDrawColor(Renderer, r: (byte)(color >> 16), g: (byte)((color >> 8) & 0xFF), b: (byte)(color & 0xFF), a: 255);

    private void DisposeWindow()
    {
        if (Renderer is not null)
        {
            SDL_DestroyRenderer(Renderer);
            Renderer = null;
        }

        if (_window is not null)
        {
            SDL_DestroyWindow(_window);
            _window = null;
        }

        // The window of the game starts SDL again.
        SDL_Quit();
    }

    private static InvalidOperationException Error() => new($"SDL: {SDL_GetError()}");
}

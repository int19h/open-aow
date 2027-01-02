using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.UI.Commands;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Platform.Menus;
using SDL;
using Xunit.Abstractions;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 454. In the desktop window the game's resolution is the window's pixel size divided by
/// the scale, as the original's windowed display followed its form's client area. A resize never
/// changes the scale or snaps the window, the window keeps a minimum of 640 by 480 game pixels, and
/// full screen keeps the resolution the game chose. The cases drive the real SDL host with a hidden
/// window, one window at a time, and log the window's pixel density. Limit: SDL reports full screen
/// for a hidden window on Windows without showing it, so the full screen cases prove the flag, the
/// sizes and the window size coming back, not a real switch of the display. A machine with pixel
/// density 1 does not exercise the points to pixels conversion. A case that asks for a scale above 1
/// runs at the largest scale the host fits to the desktop, and its output names that scale.
/// </summary>
[Collection("SDL window")]
public sealed class DesktopWindowTests(ITestOutputHelper output)
{
    private readonly ITestOutputHelper _output = output;

    private unsafe void LogDensity(string label)
        => _output.WriteLine($"{label}: pixel density {SDL_GetWindowPixelDensity(SdlWindow())}, display scale {SDL_GetWindowDisplayScale(SdlWindow())}");

    // The host applies its fit rule at start. The case reads the scale the host took.
    private void LogScale(string label, int requested, int scale)
    {
        _output.WriteLine($"{label}: requested scale {requested}, ran at scale {scale}");
        LogDensity(label);
    }

    private sealed class Sink : IDisplayEvents
    {
        public Display? Display { get; set; }
        public List<(int Width, int Height)> Resizes { get; } = [];

        // MainForm.Resize: the display resizes its back surfaces to the screen surface.
        public void Resize(int width, int height)
        {
            Resizes.Add((width, height));
            Display?.Resize();
        }

        public List<string> Files { get; } = [];

        public void OpenFile(string path) => Files.Add(path);

        public List<(int X, int Y)> Moves { get; } = [];
        public List<(int X, int Y)> Presses { get; } = [];
        public int CloseRequests { get; private set; }

        public bool CloseRequested()
        {
            CloseRequests++;
            return false;
        }

        public void MouseMove(ShiftStates shift, int x, int y) => Moves.Add((x, y));
        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) => Presses.Add((x, y));

        public FingerDrag Drag { get; set; }
        public List<(int X, int Y)> Pans { get; } = [];
        public List<int> Rolls { get; } = [];

        public FingerDrag DragAt(int x, int y) => Drag;
        public void Pan(int x, int y) => Pans.Add((x, y));
        public void MouseWheel(int steps, ShiftStates shift, int x, int y) => Rolls.Add(steps);
    }

    private sealed class Window : IDisposable
    {
        public SdlDisplayHost Host { get; }
        public Display Display { get; }
        public SdlDisplayController Controller { get; }
        public Sink Sink { get; } = new();

        public Window(int scale, int width = 640, int height = 480)
        {
            Host = new SdlDisplayHost("OpenAoW test", width: width, height: height, scale: scale, hidden: true);
            Display = new Display(null) { Host = Host, EventSink = Sink };
            Controller = new SdlDisplayController(Host);
            Sink.Display = Display;
            Assert.Equal(DisplayControllerError.Ok, Display.ActivateDisplayController(Controller));
            Pump();
        }

        public void Pump() => Host.PumpEvents(Sink);

        public (int Width, int Height) BackSurface
        {
            get
            {
                Surface back = Controller.GetSurface(1)!;
                return (back.Width, back.Height);
            }
        }

        public void Dispose()
        {
            Display.Dispose();
            Controller.Dispose();
            Host.Dispose();
        }
    }

    private static unsafe SDL_Window* SdlWindow()
    {
        int count;
        SDL_Window** windows = SDL_GetWindows(&count);
        try
        {
            Assert.Equal(1, count);
            return windows[0];
        }
        finally
        {
            SDL_free(windows);
        }
    }

    private static unsafe int ToPoints(int pixels) => (int)Math.Ceiling(pixels / SDL_GetWindowPixelDensity(SdlWindow()));

    // The user drags the window to a size in pixels.
    private static unsafe void ResizeWindow(int pixelWidth, int pixelHeight)
    {
        Assert.True(SDL_SetWindowSize(SdlWindow(), w: ToPoints(pixelWidth), h: ToPoints(pixelHeight)), userMessage: SDL_GetError());
        _ = SDL_SyncWindow(SdlWindow());
    }

    private static unsafe (int Width, int Height) WindowPixels()
    {
        int width, height;
        Assert.True(SDL_GetWindowSizeInPixels(SdlWindow(), w: &width, h: &height));
        return (width, height);
    }

    private static unsafe (int X, int Y, int Width, int Height) WindowPlace()
    {
        int x, y, width, height;
        Assert.True(SDL_GetWindowPosition(SdlWindow(), x: &x, y: &y));
        Assert.True(SDL_GetWindowSize(SdlWindow(), w: &width, h: &height));
        return (x, y, width, height);
    }

    // The place the host computes: the framed window centered in the usable area.
    private static unsafe (int X, int Y) FramedCenter(int width, int height)
    {
        SDL_Rect usable;
        Assert.True(SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(SdlWindow()), rect: &usable), userMessage: SDL_GetError());
        int top, left, bottom, right;
        if (!SDL_GetWindowBordersSize(SdlWindow(), top: &top, left: &left, bottom: &bottom, right: &right))
        {
            (top, left, bottom, right) = (SdlDisplayHost.FrameAllowanceTop, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge);
        }

        int x = usable.x + left + ((usable.w - left - right - width) / 2);
        int y = usable.y + top + ((usable.h - top - bottom - height) / 2);
        return (x, y);
    }

    // The place assertion does not hold where the compositor owns the place.
    // SDL_SetWindowPosition is the question. A refusal leaves the assertion out.
    // Any other false result still fails the test.
    private static unsafe bool ClientOwnsPlace()
    {
        int x, y;
        Assert.True(SDL_GetWindowPosition(SdlWindow(), x: &x, y: &y));
        if (SDL_SetWindowPosition(SdlWindow(), x, y))
        {
            return true;
        }

        string error = SDL_GetError() ?? "";
        Assert.True(SdlDisplayHost.CompositorDeclinedPlace(error), userMessage: error);
        return false;
    }

    [SdlWindowFact]
    public void AWindowResizeSetsTheBackSurfacesToTheWindowPixelsOverTheScale()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AWindowResizeSetsTheBackSurfacesToTheWindowPixelsOverTheScale), output: _output))
        {
            return;
        }

        const int requested = 2;
        using Window window = new(scale: requested);
        int scale = window.Host.Scale;
        LogScale("resize", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        _output.WriteLine($"window {640 * scale} by {480 * scale} pixels, image 640 by 480");
        Assert.Equal((640 * scale, 480 * scale), WindowPixels());
        Assert.Equal((640, 480), window.BackSurface);

        // 750 by 550 game pixels. At scale 2 the window is 1500 by 1100.
        int grownWidth = 750 * scale;
        int grownHeight = 550 * scale;
        ResizeWindow(grownWidth, grownHeight);
        window.Pump();
        Assert.Equal((grownWidth, grownHeight), WindowPixels());
        Assert.Equal((750, 550), window.Host.ClientSize);
        Assert.Equal((750, 550), window.BackSurface);
        Assert.Equal((750, 550), window.Sink.Resizes[^1]);
        Assert.Equal(scale, window.Host.Scale);

        // One pixel past 800 by 601 game pixels. The window keeps that size, and the image is
        // that size divided by the scale. At scale 1 the image is 801 by 602. At scale 2 the
        // window is 1601 by 1203 and the image is 800 by 601.
        int pixelWidth = (800 * scale) + 1;
        int pixelHeight = (601 * scale) + 1;
        ResizeWindow(pixelWidth, pixelHeight);
        window.Pump();
        _output.WriteLine($"window {pixelWidth} by {pixelHeight} pixels, image {pixelWidth / scale} by {pixelHeight / scale}");
        Assert.Equal((pixelWidth, pixelHeight), WindowPixels());
        Assert.Equal((pixelWidth / scale, pixelHeight / scale), window.BackSurface);
        Assert.Equal(DisplayControllerError.Ok, window.Controller.BlitSurface(1));
        Assert.Equal(scale, window.Host.Scale);
        if (scale == 1)
        {
            _output.WriteLine("scale 1 divides every window pixel, so this size leaves no remainder");
        }
        else
        {
            Assert.True(window.BackSurface.Width * scale < pixelWidth);
            Assert.True(window.BackSurface.Height * scale < pixelHeight);
        }
    }

    [SdlWindowFact]
    public unsafe void TheWindowKeepsTheMinimumImageAtTheScale()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(TheWindowKeepsTheMinimumImageAtTheScale), output: _output))
        {
            return;
        }

        const int requested = 2;
        using Window window = new(scale: requested);
        int scale = window.Host.Scale;
        LogScale("minimum", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        int minimumWidth, minimumHeight;
        Assert.True(SDL_GetWindowMinimumSize(SdlWindow(), w: &minimumWidth, h: &minimumHeight));
        Assert.Equal((ToPoints(640 * scale), ToPoints(480 * scale)), (minimumWidth, minimumHeight));

        ResizeWindow(750 * scale, 550 * scale);
        window.Pump();
        // 700 by 500 is under the scale 2 minimum and over the scale 1 minimum. A scale whose
        // minimum is not above 700 by 500 asks for one pixel under that minimum.
        int belowWidth = 640 * scale > 700 ? 700 : (640 * scale) - 1;
        int belowHeight = 480 * scale > 500 ? 500 : (480 * scale) - 1;
        _output.WriteLine($"shrink ask {belowWidth} by {belowHeight} pixels, minimum window {640 * scale} by {480 * scale}");
        ResizeWindow(belowWidth, belowHeight);
        window.Pump();
        Assert.Equal((640 * scale, 480 * scale), WindowPixels());
        Assert.Equal((640, 480), window.Host.ClientSize);
        Assert.Equal((640, 480), window.BackSurface);
    }

    // Issue 137, the owner's decision: a point in the margin around the image maps to the nearest
    // edge pixel and is inside. In the window the margin is the strip the division by the scale
    // leaves over, and a point there reaches the edge pixel, where MainForm.ScrollMap scrolls.
    // Scale 1 leaves no strip. That run checks the last pixel of the image and the name says so.
    [SdlWindowFact]
    public unsafe void APointInTheWindowedMarginMapsToTheEdgePixelAndScrollsAndHasNoMeaningAtScaleOne()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(APointInTheWindowedMarginMapsToTheEdgePixelAndScrollsAndHasNoMeaningAtScaleOne), output: _output))
        {
            return;
        }

        const int requested = 2;
        using Window window = new(scale: requested);
        int scale = window.Host.Scale;
        LogScale("margin", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        // One pixel past 800 by 601 game pixels. At scale 2 the window is 1601 by 1203.
        int pixelWidth = (800 * scale) + 1;
        int pixelHeight = (601 * scale) + 1;
        ResizeWindow(pixelWidth, pixelHeight);
        window.Pump();
        int imageWidth = pixelWidth / scale;
        int imageHeight = pixelHeight / scale;
        Assert.Equal((imageWidth, imageHeight), window.BackSurface);
        float density = SDL_GetWindowPixelDensity(SdlWindow());
        float pixelX, pixelY;
        if (scale == 1)
        {
            _output.WriteLine("scale 1 has no windowed margin. The point is the last pixel of the image.");
            pixelX = pixelWidth - 0.5f;
            pixelY = pixelHeight - 0.5f;
        }
        else
        {
            // The image fills imageWidth * scale by imageHeight * scale pixels from the top left,
            // so the last column and row of the window are the margin.
            pixelX = (imageWidth * scale) + 0.5f;
            pixelY = (imageHeight * scale) + 0.5f;
        }

        _output.WriteLine($"point {pixelX} , {pixelY} pixels, image {imageWidth} by {imageHeight}, edge {imageWidth - 1} , {imageHeight - 1}");
        SDL_WindowID id = SDL_GetWindowID(SdlWindow());
        (float x, float y) = (pixelX / density, pixelY / density);
        SDL_Event motion = new() { motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = id, x = x, y = y } };
        Assert.True(SDL_PushEvent(&motion), userMessage: SDL_GetError());
        SDL_Event press = new() { button = new SDL_MouseButtonEvent { type = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, windowID = id, button = 1, down = true, x = x, y = y } };
        Assert.True(SDL_PushEvent(&press), userMessage: SDL_GetError());
        window.Pump();
        Assert.Equal((imageWidth - 1, imageHeight - 1), window.Sink.Moves[^1]);
        Assert.Equal((imageWidth - 1, imageHeight - 1), window.Sink.Presses[^1]);
        // MainForm.ScrollMap scrolls right and down at the screen surface's last pixel.
        Surface screen = window.Controller.GetSurface(0)!;
        Assert.True(window.Sink.Moves[^1].X >= screen.Width - 1 && window.Sink.Moves[^1].Y >= screen.Height - 1);
    }

    // A drop on the window has its number. A file that macOS opens with the game has none.
    [SdlWindowTheory]
    [InlineData(true)]
    [InlineData(false)]
    public unsafe void ADroppedFileReachesTheGame(bool hasWindow)
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(ADroppedFileReachesTheGame), output: _output, hasWindow))
        {
            return;
        }

        using Window window = new(scale: 1);
        string path = Path.Combine(Path.GetTempPath(), "Sch\u00F6ne Karte \u0141.ohsm");
        nint text = Marshal.StringToCoTaskMemUTF8(path);
        try
        {
            SDL_WindowID id = hasWindow ? SDL_GetWindowID(SdlWindow()) : 0;
            SDL_Event drop = new() { drop = new SDL_DropEvent { type = SDL_EventType.SDL_EVENT_DROP_FILE, windowID = id, data = (byte*)text } };
            Assert.True(SDL_PushEvent(&drop), userMessage: SDL_GetError());
            window.Pump();
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }

        Assert.Equal([path], window.Sink.Files);
    }

    // SDL gives no list when it has no dialog, and it gives it inside of the call.
    [SdlWindowFact]
    public unsafe void ADialogThatDoesNotOpenAnswers()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(ADialogThatDoesNotOpenAnswers), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        Assert.True(SDL_SetHint(SDL_HINT_FILE_DIALOG_DRIVER, value: "none"));
        List<SaveFileAnswer> answers = [];
        SdlSaveDialogs dialogs = new(SdlWindow());

        dialogs.ChooseFile([".oasg"], answer: answers.Add);
        dialogs.PutFile(Path.Combine(Path.GetTempPath(), "Mine.oasg"), answer: answers.Add);

        Assert.Equal([new SaveFileAnswer.Failed(""), new SaveFileAnswer.Failed("")], answers);
    }

    // A finger hides the game's cursor, and any use of the mouse shows it again, without a movement too.
    [SdlWindowFact]
    public unsafe void AClickOrATurnOfTheWheelAfterATouchShowsTheCursor()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AClickOrATurnOfTheWheelAfterATouchShowsTheCursor), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        window.Pump();
        SDL_WindowID id = SDL_GetWindowID(SdlWindow());
        SDL_Event press = new() { button = new SDL_MouseButtonEvent { type = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, windowID = id, button = 1, down = true, x = 50, y = 50 } };
        SDL_Event release = new() { button = new SDL_MouseButtonEvent { type = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, windowID = id, button = 1, x = 50, y = 50 } };
        SDL_Event wheel = new() { wheel = new SDL_MouseWheelEvent { type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL, windowID = id, y = 1, mouse_x = 50, mouse_y = 50 } };
        SDL_Event motion = new() { motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = id, x = 50, y = 50 } };
        foreach (SDL_Event used in (SDL_Event[])[press, release, wheel, motion])
        {
            Push(new SDL_Event { tfinger = new SDL_TouchFingerEvent { type = SDL_EventType.SDL_EVENT_FINGER_DOWN, windowID = id, fingerID = (SDL_FingerID)7, x = 0.5f, y = 0.5f } });
            Push(new SDL_Event { tfinger = new SDL_TouchFingerEvent { type = SDL_EventType.SDL_EVENT_FINGER_UP, windowID = id, fingerID = (SDL_FingerID)7, x = 0.5f, y = 0.5f } });
            window.Pump();
            // The next pump ends the tap.
            window.Pump();
            Assert.False(window.Host.CursorShown);
            Push(used);
            window.Pump();
            Assert.True(window.Host.CursorShown, userMessage: used.Type.ToString());
        }

        static void Push(SDL_Event sdlEvent) => Assert.True(SDL_PushEvent(&sdlEvent), userMessage: SDL_GetError());
    }

    // Issue 814. Both axes of a wheel event reach the map, a notch as 96 pixels and a fraction by the unit of the driver.
    [SdlWindowFact]
    public unsafe void TheWheelMovesTheMapOnBothAxes()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(TheWheelMovesTheMapOnBothAxes), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        LogDensity("wheel");
        window.Sink.Drag = new FingerDrag(FingerDragTarget.Map);
        Push(1, -2, atMilliseconds: 1_000);
        window.Pump();
        // The first notch goes no farther than the fingers, and the next one three hexes.
        (int firstX, _) = Fine(1, 0);
        int first = Math.Min(-firstX, 96);
        Assert.Equal([(-first, -2 * first)], window.Sink.Pans);
        window.Sink.Pans.Clear();
        Push(1, -2, atMilliseconds: 1_010);
        window.Pump();
        Assert.Equal([(-96, -192)], window.Sink.Pans);

        // The next gesture, in one pump.
        window.Sink.Pans.Clear();
        for (int i = 0; i < 200; i++)
        {
            Push(-0.37f, 0.13f, atMilliseconds: 5_000 + ((ulong)i * 5));
        }

        window.Pump();
        (int wayX, int wayY) = Fine(-0.37f * 200, 0.13f * 200);
        Assert.InRange(window.Sink.Pans.Sum(pan => pan.X), low: wayX - 1, high: wayX + 1);
        Assert.InRange(window.Sink.Pans.Sum(pan => pan.Y), low: wayY - 1, high: wayY + 1);
        Assert.Empty(window.Sink.Rolls);

        // The time of the event counts, so the same pump also has the next gesture, on a list.
        window.Sink.Drag = new FingerDrag(FingerDragTarget.List, StepHeight: 20);
        window.Sink.Pans.Clear();
        Push(0, 1, atMilliseconds: 6_100);
        Push(0, 1, atMilliseconds: 7_000);
        window.Pump();
        _ = Assert.Single(window.Sink.Pans);
        Assert.Equal([1], window.Sink.Rolls);

        // Natural scrolling turned the numbers around already, and the mark of it changes nothing.
        window.Sink.Rolls.Clear();
        Push(0, 1, atMilliseconds: 8_000, direction: SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED);
        window.Pump();
        Assert.Equal([1], window.Sink.Rolls);
        window.Sink.Drag = new FingerDrag(FingerDragTarget.Map);
        window.Sink.Pans.Clear();
        Push(0, 1, atMilliseconds: 9_000, direction: SDL_MouseWheelDirection.SDL_MOUSEWHEEL_FLIPPED);
        window.Pump();
        Assert.True(Assert.Single(window.Sink.Pans).Y > 0);

        static (int X, int Y) Fine(float x, float y)
        {
            float pixels = (WheelUnit.Find(SDL_GetCurrentVideoDriver()) ?? WheelUnit.Unknown).Points * SDL_GetWindowDisplayScale(SdlWindow());
            return ((int)(-x * pixels), (int)(y * pixels));
        }

        static void Push(float x, float y, ulong atMilliseconds, SDL_MouseWheelDirection direction = SDL_MouseWheelDirection.SDL_MOUSEWHEEL_NORMAL)
        {
            SDL_Event wheel = new() { wheel = new SDL_MouseWheelEvent { type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL, timestamp = atMilliseconds * 1_000_000, windowID = SDL_GetWindowID(SdlWindow()), x = x, y = y, direction = direction, mouse_x = 50, mouse_y = 50 } };
            Assert.True(SDL_PushEvent(&wheel), userMessage: SDL_GetError());
        }
    }

    // Issue 814. An event without a time counts from its arrival, so a gesture ends. SDL gives an event its time in
    // SDL_PushEvent, and SDL_PeepEvents adds it as it is.
    [SdlWindowFact]
    public unsafe void AWheelEventWithoutATimeEndsItsGesture()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AWheelEventWithoutATimeEndsItsGesture), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        foreach (bool isPushed in (bool[])[true, false])
        {
            window.Sink.Drag = new FingerDrag(FingerDragTarget.List, StepHeight: 20);
            window.Sink.Rolls.Clear();
            window.Sink.Pans.Clear();
            Send(isPushed);
            window.Pump();
            Assert.Equal([1], window.Sink.Rolls);
            SDL_Delay(WheelScroll.GestureMilliseconds + 50);
            window.Sink.Drag = new FingerDrag(FingerDragTarget.Map);
            Send(isPushed);
            window.Pump();
            Assert.Equal([1], window.Sink.Rolls);
            _ = Assert.Single(window.Sink.Pans);
            SDL_Delay(WheelScroll.GestureMilliseconds + 50);
        }

        static void Send(bool isPushed)
        {
            SDL_Event wheel = new() { wheel = new SDL_MouseWheelEvent { type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL, windowID = SDL_GetWindowID(SdlWindow()), y = 1, mouse_x = 50, mouse_y = 50 } };
            Assert.True(isPushed ? SDL_PushEvent(&wheel) : SDL_PeepEvents(&wheel, numevents: 1, action: SDL_EventAction.SDL_ADDEVENT, minType: 0, maxType: 0) == 1, userMessage: SDL_GetError());
        }
    }

    // Issue 814. A pinch on a trackpad magnifies the picture about its place, and a second one shows the whole picture again.
    [SdlWindowFact]
    public unsafe void APinchOnATrackpadMagnifiesThePicture()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(APinchOnATrackpadMagnifiesThePicture), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        LogDensity("pinch");
        (int X, int Y) center = PointAt(100, 100), whole = PointAt(150, 130), other = PointAt(200, 160);
        PushPinch(2);
        Near(whole, PointAt(200, 160));
        // The place of the pinch stays.
        Near(center, PointAt(100, 100));
        PushPinch(0.5f);
        Assert.Equal(other, PointAt(200, 160));
        // The shared method, for the recognizer of iOS.
        float x, y;
        SDL_Renderer* renderer = SDL_GetRenderer(SdlWindow());
        Assert.True(SDL_RenderCoordinatesFromWindow(renderer, window_x: 100, window_y: 100, &x, &y));
        window.Host.Magnify(2, x, y);
        window.Host.EndMagnify();
        Near(whole, PointAt(200, 160));
        window.Host.Magnify(float.NaN, x, y);
        window.Host.Magnify(0, x, y);
        Near(whole, PointAt(200, 160));
        window.Host.Magnify(0.52f, x, y);
        window.Host.EndMagnify();
        Assert.Equal(other, PointAt(200, 160));

        static void Near((int X, int Y) expected, (int X, int Y) actual)
        {
            Assert.InRange(actual.X, low: expected.X - 1, high: expected.X + 1);
            Assert.InRange(actual.Y, low: expected.Y - 1, high: expected.Y + 1);
        }

        (int X, int Y) PointAt(float x, float y)
        {
            SDL_Event motion = new() { motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = SDL_GetWindowID(SdlWindow()), x = x, y = y } };
            Assert.True(SDL_PushEvent(&motion), userMessage: SDL_GetError());
            window.Pump();
            return window.Sink.Moves[^1];
        }

        void PushPinch(float scale)
        {
            foreach (SDL_EventType type in new[] { SDL_EventType.SDL_EVENT_PINCH_BEGIN, SDL_EventType.SDL_EVENT_PINCH_UPDATE, SDL_EventType.SDL_EVENT_PINCH_END })
            {
                SDL_Event pinch = new() { pinch = new SDL_PinchFingerEvent { type = type, windowID = SDL_GetWindowID(SdlWindow()), scale = scale, focus_x = 100, focus_y = 100 } };
                Assert.True(SDL_PushEvent(&pinch), userMessage: SDL_GetError());
            }

            window.Pump();
        }
    }

    // The owner's decision on issue 454 (graphics.md 7.4): a start scale whose 640 by 480 minimum
    // does not fit the desktop's usable area takes the largest scale that fits, once at start.
    [SdlWindowFact]
    public unsafe void AScaleTooLargeForTheDesktopTakesTheLargestThatFitsOnceAtStart()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AScaleTooLargeForTheDesktopTakesTheLargestThatFitsOnceAtStart), output: _output))
        {
            return;
        }

        // A scale no desktop holds, so the cap always acts.
        const int requested = 1_000;
        using Window window = new(scale: requested);
        LogDensity("scale 1000 requested");
        SDL_Rect usable;
        Assert.True(SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(SdlWindow()), rect: &usable), userMessage: SDL_GetError());
        int scale = window.Host.Scale;
        int minimumWidth, minimumHeight;
        Assert.True(SDL_GetWindowMinimumSize(SdlWindow(), w: &minimumWidth, h: &minimumHeight));
        _output.WriteLine($"usable {usable.w} by {usable.h} points, scale {scale}, minimum window {minimumWidth} by {minimumHeight} points");
        // The expected scale from SDL's own answers: the usable area less the window frame (or the
        // host's allowance when SDL cannot measure the frame), in pixels, over the minimum image.
        int top, left, bottom, right;
        bool measured = SDL_GetWindowBordersSize(SdlWindow(), top: &top, left: &left, bottom: &bottom, right: &right);
        if (!measured)
        {
            (top, left, bottom, right) = (SdlDisplayHost.FrameAllowanceTop, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge);
        }

        float density = SDL_GetWindowPixelDensity(SdlWindow());
        int expected = Math.Clamp(Math.Min((int)((usable.w - left - right) * density) / 640, (int)((usable.h - top - bottom) * density) / 480), 1, requested);
        _output.WriteLine($"frame measured {measured}: top {top} left {left} bottom {bottom} right {right}, expected scale {expected}");
        Assert.Equal(expected, scale);

        // The framed window lies inside the usable area: the start places it after sizing it.
        int windowX, windowY, windowWidth, windowHeight;
        Assert.True(SDL_GetWindowPosition(SdlWindow(), x: &windowX, y: &windowY));
        Assert.True(SDL_GetWindowSize(SdlWindow(), w: &windowWidth, h: &windowHeight));
        _output.WriteLine($"window at {windowX}, {windowY}, {windowWidth} by {windowHeight} points, usable from {usable.x}, {usable.y}");
        // The place assertion does not hold where the compositor owns the place.
        if (ClientOwnsPlace())
        {
            Assert.True(windowX - left >= usable.x && windowY - top >= usable.y
                && windowX + windowWidth + right <= usable.x + usable.w && windowY + windowHeight + bottom <= usable.y + usable.h,
                userMessage: $"framed window {windowX - left}, {windowY - top} to {windowX + windowWidth + right}, {windowY + windowHeight + bottom} past usable {usable.x}, {usable.y} to {usable.x + usable.w}, {usable.y + usable.h}");
            Assert.Equal(FramedCenter(windowWidth, windowHeight), (windowX, windowY));
        }
        Assert.Equal((ToPoints(640 * scale), ToPoints(480 * scale)), (minimumWidth, minimumHeight));
        Assert.Equal((640 * scale, 480 * scale), WindowPixels());
        Assert.Equal((640, 480), window.Host.ClientSize);
        Assert.Equal((640, 480), window.BackSurface);

        // A resize keeps the scale the start took.
        ResizeWindow(700 * scale, 500 * scale);
        window.Pump();
        Assert.Equal(scale, window.Host.Scale);
        Assert.Equal((700, 500), window.BackSurface);
    }

    // Issue 663. The minimum image of a phone, smaller than the original's in height.
    [SdlWindowFact]
    public unsafe void ALowerMinimumImageIsTheStartAndTheMinimumOfTheWindow()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(ALowerMinimumImageIsTheStartAndTheMinimumOfTheWindow), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1, width: 734, height: 372);
        Assert.Equal((734, 372), window.Host.MinimumImage);
        Assert.Equal((734, 372), window.Host.ClientSize);
        Assert.Equal((734, 372), window.BackSurface);
        int minimumWidth, minimumHeight;
        Assert.True(SDL_GetWindowMinimumSize(SdlWindow(), w: &minimumWidth, h: &minimumHeight));
        Assert.Equal((ToPoints(734), ToPoints(372)), (minimumWidth, minimumHeight));
    }

    // Issue 663. A minimum image no desktop holds: the scale is 1, and the image keeps its size
    // whatever window the desktop allows.
    [SdlWindowFact]
    public void AMinimumImageAboveTheDesktopKeepsItsSizeAtScaleOne()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AMinimumImageAboveTheDesktopKeepsItsSizeAtScaleOne), output: _output))
        {
            return;
        }

        int desktopWidth, desktopHeight;
        using (Window probe = new(scale: 1))
        {
            (desktopWidth, desktopHeight) = probe.Host.DesktopSize;
        }

        using Window window = new(scale: 3, width: desktopWidth + 200, height: desktopHeight + 200);
        _output.WriteLine($"desktop {desktopWidth} by {desktopHeight}, window {WindowPixels()}");
        Assert.Equal(1, window.Host.Scale);
        Assert.Equal((desktopWidth + 200, desktopHeight + 200), window.Host.ClientSize);
        Assert.Equal((desktopWidth + 200, desktopHeight + 200), window.BackSurface);
    }

    // The start scale's arithmetic with hand-computed values: a measured frame, the allowance on each
    // side of a boundary, pixel density 2, and a desktop smaller than the minimum image.
    [Theory]
    [InlineData(8, 3_840, 2_064, 58, 13, 13, 13, 1f, 4)] // 3814 / 640 = 5, 1993 / 480 = 4
    [InlineData(3, 1_920, 1_040, SdlDisplayHost.FrameAllowanceTop, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, 1f, 2)] // 960 / 480 = 2
    [InlineData(3, 1_920, 1_039, SdlDisplayHost.FrameAllowanceTop, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, 1f, 1)] // 959 / 480 = 1
    [InlineData(8, 1_920, 1_080, 0, 0, 0, 0, 2f, 4)] // 3840 / 640 = 6, 2160 / 480 = 4
    [InlineData(3, 1_920, 1_080, 0, 0, 0, 0, 2f, 3)] // the request bounds it
    [InlineData(4, 600, 400, 0, 0, 0, 0, 1f, 1)] // at least 1
    public void TheStartScaleIsTheLargestWholeScaleThatFits(int requested, int usableWidth, int usableHeight, int top, int left, int bottom, int right, float density, int expected)
        => Assert.Equal(expected, SdlDisplayHost.FittingScale(requested, usableWidth, usableHeight, top, left, bottom, right, density, minimumWidth: 640, minimumHeight: 480));

    // The size wait reads a size the test supplies. A match on the first read does not pump or wait.
    [Fact]
    public void ASizeThatAlreadyMatchesDoesNotWait()
    {
        int pumps = 0;
        (int width, int height, bool applied) = SdlDisplayHost.SizeForPlace(1_280, requestedHeight: 960, readSize: () => (1_280, 960), pump: () => pumps++);
        Assert.True(applied);
        Assert.Equal((1_280, 960), (width, height));
        Assert.Equal(0, pumps);
    }

    // Two old reads, then the requested size. The wait is two steps of 20 ms and the size counts as applied.
    [Fact]
    public void ASizeReadWithinTheBudgetIsApplied()
    {
        int reads = 0;
        long now = 0;
        List<int> waits = [];
        (int width, int height, bool applied) = SdlDisplayHost.SizeForPlace(
            1_280,
            requestedHeight: 960,
            readSize: () => ++reads < 3 ? (640, 480) : (1_280, 960),
            pump: () => { },
            milliseconds: () => now,
            wait: milliseconds =>
            {
                waits.Add(milliseconds);
                now += milliseconds;
            });
        Assert.True(applied);
        Assert.Equal((1_280, 960), (width, height));
        Assert.Equal([20, 20], waits);
        Assert.Equal(40, now);
    }

    // A read that stays at another size uses up the half second. Applied stays false and the read size comes back.
    [Fact]
    public void ASizeThatStillDiffersAfterHalfASecondIsNotApplied()
    {
        long now = 0;
        int pumps = 0;
        List<int> waits = [];
        (int width, int height, bool applied) = SdlDisplayHost.SizeForPlace(
            1_280,
            requestedHeight: 960,
            readSize: () => (800, 600),
            pump: () => pumps++,
            milliseconds: () => now,
            wait: milliseconds =>
            {
                waits.Add(milliseconds);
                now += milliseconds;
            });
        Assert.False(applied);
        Assert.Equal((800, 600), (width, height));
        Assert.Equal(25, pumps);
        Assert.Equal(25, waits.Count);
        Assert.All(waits, milliseconds => Assert.Equal(20, milliseconds));
        Assert.Equal(500, now);
    }

    [SdlWindowFact]
    public void FullScreenKeepsItsResolutionAndTheWindowComesBackAtItsSize()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(FullScreenKeepsItsResolutionAndTheWindowComesBackAtItsSize), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        LogDensity("scale 1");
        ResizeWindow(1_000, 700);
        window.Pump();
        Assert.Equal((1_000, 700), window.BackSurface);

        // The swap to full screen through the display, with the handler giving the full screen its
        // size as MainForm does (AoWUnit.pas:448).
        window.Display.SetSwapDisplayControllerHandler(_ =>
        {
            if (window.Host.Fullscreen)
            {
                window.Display.ResizeBackSurfaces(800, 600);
            }
        });
        Assert.Equal(DisplayControllerError.Ok, window.Display.SwapDisplayController());
        Assert.True(window.Host.Fullscreen);
        window.Pump();
        Assert.Equal((800, 600), window.Host.ClientSize);
        Assert.Equal((800, 600), window.BackSurface);
        Assert.Equal(DisplayControllerError.Ok, window.Controller.BlitSurface(1));
        window.Pump();
        Assert.Equal((800, 600), window.BackSurface);

        // The swap back: the window returns at its size, and the back surfaces follow it.
        Assert.Equal(DisplayControllerError.Ok, window.Display.SwapDisplayController());
        window.Pump();
        Assert.False(window.Host.Fullscreen);
        Assert.Equal((1_000, 700), WindowPixels());
        Assert.Equal((1_000, 700), window.BackSurface);
        Assert.Equal(1, window.Host.Scale);
    }

    // Issue 781. A scale the desktop holds still changes the 640 by 480 the window was created at.
    // The framed window is centered on that size.
    [SdlWindowFact]
    public void AScaleAboveOneStartsCenteredInTheUsableArea()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AScaleAboveOneStartsCenteredInTheUsableArea), output: _output))
        {
            return;
        }

        const int requested = 2;
        using Window window = new(scale: requested);
        int scale = window.Host.Scale;
        LogScale("scale 2", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        (int x, int y, int width, int height) = WindowPlace();
        _output.WriteLine($"window at {x}, {y}, {width} by {height} points");
        Assert.Equal((ToPoints(640 * scale), ToPoints(480 * scale)), (width, height));
        // The place assertion does not hold where the compositor owns the place.
        if (ClientOwnsPlace())
        {
            Assert.Equal(FramedCenter(width, height), (x, y));
        }
    }

    // Issue 781. Full screen entered while the window is still hidden stores the windowed place.
    // A desktop that fits only scale 1 still returns to that place.
    [SdlWindowFact]
    public void FullScreenAtAFittedScaleReturnsToTheCenteredPlace()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(FullScreenAtAFittedScaleReturnsToTheCenteredPlace), output: _output))
        {
            return;
        }

        const int requested = 1_000;
        using Window window = new(scale: requested);
        int scale = window.Host.Scale;
        LogScale("fullscreen place", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        (int x, int y, int width, int height) = WindowPlace();
        _output.WriteLine($"before full screen at {x}, {y}, {width} by {height} points");
        Assert.Equal((ToPoints(640 * scale), ToPoints(480 * scale)), (width, height));
        // The place assertion does not hold where the compositor owns the place.
        bool placeHolds = ClientOwnsPlace();
        if (placeHolds)
        {
            Assert.Equal(FramedCenter(width, height), (x, y));
        }

        window.Host.Fullscreen = true;
        window.Pump();
        Assert.True(window.Host.Fullscreen);
        window.Host.Fullscreen = false;
        window.Pump();
        Assert.False(window.Host.Fullscreen);
        (int backX, int backY, int backWidth, int backHeight) = WindowPlace();
        _output.WriteLine($"after full screen at {backX}, {backY}, {backWidth} by {backHeight} points");
        if (placeHolds)
        {
            Assert.Equal((x, y, width, height), (backX, backY, backWidth, backHeight));
        }
        else
        {
            Assert.Equal((width, height), (backWidth, backHeight));
        }
    }

    // Issue 781. A resize of the open window keeps the top left. The start is the only place that centers.
    [SdlWindowFact]
    public void AResizeOfTheOpenWindowKeepsItsTopLeft()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(AResizeOfTheOpenWindowKeepsItsTopLeft), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        (int x, int y, int width, int height) = WindowPlace();
        _output.WriteLine($"start at {x}, {y}, {width} by {height} points");
        // The place assertion does not hold where the compositor owns the place.
        bool placeHolds = ClientOwnsPlace();
        if (placeHolds)
        {
            Assert.Equal(FramedCenter(width, height), (x, y));
        }

        (int pixelWidth, int pixelHeight) = WindowPixels();
        ResizeWindow(pixelWidth + 80, pixelHeight + 40);
        window.Pump();
        (int nextX, int nextY, int nextWidth, int nextHeight) = WindowPlace();
        _output.WriteLine($"resized at {nextX}, {nextY}, {nextWidth} by {nextHeight} points");
        if (placeHolds)
        {
            Assert.Equal((x, y), (nextX, nextY));
        }

        Assert.True(nextWidth > width && nextHeight > height);
    }

    [SdlWindowFact]
    public unsafe void ChangingScaleMapsTheNextMouseEventWithTheNewScale()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(ChangingScaleMapsTheNextMouseEventWithTheNewScale), output: _output))
        {
            return;
        }

        const int requested = 2;
        using Window window = new(scale: 1);
        window.Host.Scale = requested;
        window.Pump();
        int scale = window.Host.Scale;
        LogScale("next mouse event", requested: requested, scale: scale);
        Assert.InRange(scale, low: 1, high: requested);
        Assert.Equal(requested, window.Host.RequestedScale);
        float density = SDL_GetWindowPixelDensity(SdlWindow());
        SDL_WindowID id = SDL_GetWindowID(SdlWindow());
        SDL_Event motion = new() { motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = id, x = 100 / density, y = 80 / density } };
        Assert.True(SDL_PushEvent(&motion), userMessage: SDL_GetError());
        window.Pump();
        Assert.Equal((100 / scale, 80 / scale), window.Sink.Moves[^1]);

        window.Host.Scale = 1;
        window.Pump();
        SDL_Event secondMotion = new() { motion = new SDL_MouseMotionEvent { type = SDL_EventType.SDL_EVENT_MOUSE_MOTION, windowID = id, x = 400 / density, y = 400 / density } };
        Assert.True(SDL_PushEvent(&secondMotion), userMessage: SDL_GetError());
        window.Pump();
        (int outputWidth, int outputHeight) = WindowPixels();
        Assert.Equal((400 - ((outputWidth - 640) / 2), 400 - ((outputHeight - 480) / 2)), window.Sink.Moves[^1]);
    }

    private sealed class Dialogs : IDialogService
    {
        public List<string> Texts { get; } = [];

        public int Show(DialogRequest request)
        {
            Texts.Add(request.Text);
            return request.DefaultResult;
        }
    }

    private static unsafe void PushWindowModeEvent(SDL_EventType type)
    {
        SDL_Event sdlEvent = new() { window = new SDL_WindowEvent { type = type, windowID = SDL_GetWindowID(SdlWindow()) } };
        Assert.True(SDL_PushEvent(&sdlEvent), userMessage: SDL_GetError());
    }

    // Alt+Return as SDL delivers it, through the host's event pump and input mapper.
    private static unsafe void PushAltReturn()
    {
        SDL_WindowID id = SDL_GetWindowID(SdlWindow());
        foreach (SDL_EventType type in new[] { SDL_EventType.SDL_EVENT_KEY_DOWN, SDL_EventType.SDL_EVENT_KEY_UP })
        {
            SDL_Event ev = new() { key = new SDL_KeyboardEvent { type = type, windowID = id, key = (SDL_Keycode)13, scancode = (SDL_Scancode)40, mod = (SDL_Keymod)0x01_00 } };
            Assert.True(SDL_PushEvent(&ev), userMessage: SDL_GetError());
        }
    }

    [SdlWindowFact]
    public unsafe void WindowCloseAndQuitInOneDrainRequestCloseOnce()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(WindowCloseAndQuitInOneDrainRequestCloseOnce), output: _output))
        {
            return;
        }

        using Window window = new(scale: 1);
        SDL_Event close = new()
        {
            type = (uint)SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED,
        };
        close.window.windowID = SDL_GetWindowID(SdlWindow());
        SDL_Event quit = new() { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
        Assert.True(SDL_PushEvent(&close), userMessage: SDL_GetError());
        Assert.True(SDL_PushEvent(&quit), userMessage: SDL_GetError());

        window.Pump();

        Assert.Equal(1, window.Sink.CloseRequests);
    }

    // The game's switches through the video dialog and Alt+Return, on the real host. The rows ask
    // for scales 1 and 2. The host fits a request the desktop cannot hold, and the case follows
    // the scale the host took. The game's startup changes process-wide state, so the cases run in
    // a fresh test process, which takes the requested scale from its environment and passes the
    // other row. That process starts the SDL window-test host, and the host's main thread does
    // the window work.
    [InstalledManifestWindowTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TheVideoDialogSwitchesBetweenFullScreenAndTheWindowAndBack(int scale)
    {
        string? isolated = Environment.GetEnvironmentVariable("AOW_DESKTOP_WINDOW_ISOLATED");
        if (isolated is null)
        {
            ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("vstest");
            start.ArgumentList.Add(typeof(DesktopWindowTests).Assembly.Location);
            start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(DesktopWindowTests)}.{nameof(TheVideoDialogSwitchesBetweenFullScreenAndTheWindowAndBack)}");
            start.ArgumentList.Add("/logger:console;verbosity=detailed");
            start.Environment["AOW_DESKTOP_WINDOW_ISOLATED"] = scale.ToString(CultureInfo.InvariantCulture);
            using Process process = Process.Start(start)!;
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            // The isolated row starts the SDL window-test host, which allows 300 seconds.
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(360));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            string log = await output + await errors;
            _output.WriteLine(log);
            Assert.True(process.ExitCode == 0 && Regex.IsMatch(log, pattern: @"Total tests: 2\s+Passed: 2\s"), userMessage: log);
            return;
        }

        if (isolated != scale.ToString(CultureInfo.InvariantCulture))
        {
            return;
        }

        if (SdlWindowTestHost.Dispatch(typeof(DesktopWindowTests), methodName: nameof(TheVideoDialogSwitchesBetweenFullScreenAndTheWindowAndBack), output: _output, arguments: [scale]))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-454-");
        InstalledGameGuard guard = new(InstalledSave.Root);
        Dialogs dialogs = new();
        try
        {
            using SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale, fullscreen: false, hidden: true, dialogs: dialogs, vsync: false);
            RtlHost.InstallHost(host);
            host.Settings.Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            using MainForm form = MainForm.Create(host.Display);
            void Frames(int count) => form.Run((int)form.Display.PresentedFrames + count);
            (int Width, int Height) BackSurface() => (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight);
            VideoDialog video = form.UI.VideoDialog;
            Frames(3);
            int ranScale = host.Display.Scale;
            LogDensity($"game requested scale {scale}, ran at scale {ranScale}");
            Assert.InRange(ranScale, low: 1, high: scale);
            _output.WriteLine($"resize {1_000 * ranScale} by {700 * ranScale} pixels, image 1000 by 700");
            Assert.False(host.Display.Fullscreen);
            Assert.Equal((640, 480), BackSurface());

            // The window follows the user's resize, and the layout follows the back surfaces.
            // At scale 2 the window is 2000 by 1400 and the image stays 1000 by 700.
            ResizeWindow(1_000 * ranScale, 700 * ranScale);
            Frames(2);
            Assert.Equal((1_000, 700), BackSurface());
            Assert.Equal((1_000, 700), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));

            // The full screen box switches modes, and the scale list keeps the running scale.
            video.ShowModes();
            Assert.True(video.DisplayModesList.Items.Count > 0);
            video.DisplayModesList.Selected = ranScale - 1;
            video.FullscreenCheckBox.Checked = true;
            video.FullscreenCBChange(video.FullscreenCheckBox);
            video.ApplyBtnClick();
            Frames(2);
            Assert.True(host.Display.Fullscreen);
            (int Width, int Height) mode = (host.Display.OutputSize.Width / ranScale, host.Display.OutputSize.Height / ranScale);
            Assert.Equal(mode, BackSurface());
            Assert.Equal(ranScale, host.Display.RequestedScale);
            Assert.Equal(ranScale - 1, video.CurrentMode());

            // Clearing the box switches back, and the window returns at its size.
            video.FullscreenCheckBox.Checked = false;
            video.FullscreenCBChange(video.FullscreenCheckBox);
            video.ApplyBtnClick();
            Frames(2);
            Assert.False(host.Display.Fullscreen);
            Assert.Equal((1_000, 700), BackSurface());
            Assert.Equal(ranScale - 1, video.CurrentMode());

            // Alt+Return swaps to the chosen full screen size and back to the window.
            PushAltReturn();
            Frames(2);
            Assert.True(host.Display.Fullscreen);
            Assert.Equal(mode, BackSurface());
            PushAltReturn();
            Frames(2);
            Assert.False(host.Display.Fullscreen);
            Assert.Equal((1_000, 700), BackSurface());
            Assert.Equal(ranScale, host.Display.Scale);

            video.ShowModes();
            Assert.False(video.FullscreenCheckBox.Checked);
            host.Display.Fullscreen = true;
            PushWindowModeEvent(SDL_EventType.SDL_EVENT_WINDOW_ENTER_FULLSCREEN);
            Frames(2);
            Assert.True(video.FullscreenCheckBox.Checked);
            host.Display.Fullscreen = false;
            PushWindowModeEvent(SDL_EventType.SDL_EVENT_WINDOW_LEAVE_FULLSCREEN);
            Frames(2);
            Assert.False(video.FullscreenCheckBox.Checked);
            Assert.Empty(dialogs.Texts);
            guard.Verify();
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }
}

[CollectionDefinition("SDL window", DisableParallelization = true)]
public sealed class SdlWindowCollection;

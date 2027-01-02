using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Platform;
using SDL;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 824. SDL has the new size of a window while events from before it still wait in the queue. Each case puts
/// events into the queue, gives a hidden window its new size, and then lets the host read the queue. An event before
/// the size event belongs to the old window, and one after it to the new window. The image has 640 by 480 pixels at
/// scale 1. The old window shows it at 0, 0 and the new one, 1000 by 800 pixels, at 180, 160.
/// </summary>
[Collection("SDL window")]
public sealed class SizeChangeQueue824Tests
{
    private const ulong FirstFinger = 7;
    private const ulong SecondFinger = 8;
    private const int NewWidth = 1_000;
    private const int NewHeight = 800;

    // The finger stands still while the tablet turns. Measured on an iPad mini: the map jumped by 287 and 522 pixels.
    [SdlWindowFact]
    public void AFingerThatStandsStillDoesNotMoveTheMap()
        => Run(nameof(AFingerThatStandsStillDoesNotMoveTheMap), play: session =>
        {
            session.Sink.Drag = new FingerDrag(FingerDragTarget.Map);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.25f, y: 0.25f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.5f, y: 0.5f);
            session.Pump();
            Assert.Equal("move 160,120|move -1,-1|pan 160,120", session.Sink.Take());

            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.5f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.75f, y: 0.5f);
            session.Resize();
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.25f, y: 0.25f);
            session.Pump();
            Assert.Equal("pan 160,0|resize", session.Sink.Take());
        });

    [SdlWindowFact]
    public void ATapClicksWhereTheFingerWas()
        => Run(nameof(ATapClicksWhereTheFingerWas), play: session =>
        {
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.25f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, x: 0.25f, y: 0.5f);
            session.Resize();
            session.Pump();
            session.Pump();
            Assert.Equal("move 160,240|down Left 160,240|up Left 160,240|move -1,-1|resize", session.Sink.Take());

            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.5f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, x: 0.5f, y: 0.5f);
            session.Pump();
            Assert.Equal("move 320,240|down Left 320,240", session.Sink.Take());
        });

    // The finger is down before the turn starts, and only its lift waits.
    [SdlWindowFact]
    public void AHoldAndADragOfABoxEndInTheOldWindow()
        => Run(nameof(AHoldAndADragOfABoxEndInTheOldWindow), play: session =>
        {
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.25f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.5f, y: 0.5f);
            session.Pump();
            Assert.Equal("move 160,240|down Left 160,240|move 320,240", session.Sink.Take());

            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.75f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, x: 0.75f, y: 0.5f);
            session.Resize();
            session.Pump();
            Assert.Equal("move 480,240|up Left 480,240|move -1,-1|resize", session.Sink.Take());
        });

    [SdlWindowFact]
    public void APinchMovesTheMapByTheWayInTheOldWindow()
        => Run(nameof(APinchMovesTheMapByTheWayInTheOldWindow), play: session =>
        {
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.25f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, x: 0.5f, y: 0.5f, finger: SecondFinger);
            session.Pump();
            _ = session.Sink.Take();

            // Both fingers go 80 pixels to the right. They are still down when the size event comes.
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.375f, y: 0.5f);
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.625f, y: 0.5f, finger: SecondFinger);
            session.Resize();
            session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, x: 0.5f, y: 0.5f);
            session.Pump();
            Assert.Equal("pan 80,0|move -1,-1|resize", session.Sink.Take());
        });

    [SdlWindowFact]
    public void AMouseClicksInTheWindowThatItWasIn()
        => Run(nameof(AMouseClicksInTheWindowThatItWasIn), play: session =>
        {
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 160, pixelY: 240);
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, pixelX: 160, pixelY: 240);
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, pixelX: 160, pixelY: 240);
            session.Resize();
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 500, pixelY: 400);
            session.Pump();
            Assert.Equal("move 160,240|down Left 160,240|up Left 160,240|resize|move 320,240", session.Sink.Take());
        });

    [SdlWindowFact]
    public void AWheelRollsInTheWindowThatItWasIn()
        => Run(nameof(AWheelRollsInTheWindowThatItWasIn), play: session =>
        {
            session.PushWheel(pixelX: 160, pixelY: 240);
            session.Resize();
            session.Pump();
            Assert.Equal("wheel 1 160,240|resize", session.Sink.Take());
        });

    // The place of the pinch stays, and the mouse after it goes through the magnified picture.
    [SdlWindowFact]
    public void ATrackpadPinchMagnifiesAboutItsPlaceInTheOldWindow()
        => Run(nameof(ATrackpadPinchMagnifiesAboutItsPlaceInTheOldWindow), play: session =>
        {
            session.PushPinch(scale: 2, pixelX: 240, pixelY: 200);
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 320, pixelY: 240);
            session.Resize();
            // The image point in the middle of the glass stays there: 280, 220 was it.
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 500, pixelY: 400);
            session.Pump();
            Assert.Equal("move 280,220|resize|move 280,220", session.Sink.Take());
        });

    [SdlWindowFact]
    public void APenHoversInTheWindowThatItWasIn()
        => Run(nameof(APenHoversInTheWindowThatItWasIn), play: session =>
        {
            session.PushPen(pixelX: 160, pixelY: 240);
            session.Resize();
            session.PushPen(pixelX: 500, pixelY: 400);
            session.Pump();
            Assert.Equal("move 160,240|move -1,-1|resize|move 320,240", session.Sink.Take());
        });

    // A system can change the window without a size event. The empty queue ends the old window then.
    [SdlWindowFact]
    public void ASizeWithoutAnEventCountsFromTheEndOfTheQueue()
        => Run(nameof(ASizeWithoutAnEventCountsFromTheEndOfTheQueue), play: session =>
        {
            session.Resize();
            SDL_FlushEvents((uint)SDL_EventType.SDL_EVENT_WINDOW_FIRST, maxType: (uint)SDL_EventType.SDL_EVENT_WINDOW_LAST);
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 160, pixelY: 240);
            session.Pump();
            Assert.Equal("move 160,240|resize", session.Sink.Take());
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 500, pixelY: 400);
            session.Pump();
            Assert.Equal("move 320,240", session.Sink.Take());
        });

    // The game gives the image another size in the handler of a click. The windows of the game stand in the new image
    // from there, so the events that still wait belong to it too.
    [SdlWindowFact]
    public void AnImageOfAnotherSizeTakesTheRealWindowAtOnce()
        => Run(nameof(AnImageOfAnotherSizeTakesTheRealWindowAtOnce), play: session =>
        {
            session.Resize();
            session.Host.ResizeImage(NewWidth, NewHeight);
            session.PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX: 900, pixelY: 700);
            session.Pump();
            Assert.Equal("resize|move 900,700", session.Sink.Take());
        });

    // Drawing does not wait for the event. The picture is in the middle of the new window at once. It is also
    // the first picture of this window, as at the start of the game with a scale or in full screen.
    [SdlWindowFact]
    public void TheNextPictureIsOnTheRealWindowBeforeTheEventIsRead()
        => Run(nameof(TheNextPictureIsOnTheRealWindowBeforeTheEventIsRead), play: CheckTheNextPicture);

    [SdlWindowFact]
    public void ALaterPictureIsOnTheRealWindowBeforeTheEventIsRead()
        => Run(nameof(ALaterPictureIsOnTheRealWindowBeforeTheEventIsRead), play: session =>
        {
            session.PresentWhite();
            CheckTheNextPicture(session);
        });

    private static void CheckTheNextPicture(Session session)
    {
        (byte Red, byte Green, byte Blue)? corner = null, middle = null, inside = null;
        session.Host.BeforePresentForTests = () =>
        {
            corner = session.Host.ReadRenderPixel(0, 0);
            inside = session.Host.ReadRenderPixel(180, 160);
            middle = session.Host.ReadRenderPixel(500, 400);
        };
        session.Resize();
        session.PresentWhite();
        Assert.Equal(((byte)0, (byte)0, (byte)0), corner);
        Assert.Equal(((byte)255, (byte)255, (byte)255), inside);
        Assert.Equal(((byte)255, (byte)255, (byte)255), middle);

        // The picture moved nothing for the input.
        session.PushMouseBeforeTheSize(pixelX: 160, pixelY: 240);
        session.Pump();
        Assert.Equal("move 160,240|resize", session.Sink.Take());
    }

    private static void Run(string name, Action<Session> play)
    {
        if (SdlWindowTestHost.Dispatch(typeof(SizeChangeQueue824Tests), methodName: name, output: null))
        {
            return;
        }

        using Session session = new();
        play(session);
    }

    private sealed class Sink : IDisplayEvents
    {
        private readonly List<string> _calls = [];

        public FingerDrag Drag { get; set; }

        public FingerDrag DragAt(int x, int y) => Drag;

        public void Resize(int width, int height) => _calls.Add((width, height) == (NewWidth, NewHeight) ? "resize" : $"resize {width},{height}");

        public void MouseMove(ShiftStates shift, int x, int y) => _calls.Add($"move {x},{y}");

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"down {button} {x},{y}");

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"up {button} {x},{y}");

        public void MouseWheel(int steps, ShiftStates shift, int x, int y) => _calls.Add($"wheel {steps} {x},{y}");

        public void Pan(int x, int y) => _calls.Add($"pan {x},{y}");

        public string Take()
        {
            string calls = string.Join('|', values: _calls);
            _calls.Clear();
            return calls;
        }
    }

    private sealed unsafe class Session : IDisposable
    {
        private readonly SDL_Window* _window;
        private readonly SDL_WindowID _windowId;
        private readonly float _density;

        public SdlDisplayHost Host { get; } = new("OpenAoW test", hidden: true) { VSync = false, HasFocusForTests = true };

        public Sink Sink { get; } = new();

        public Session()
        {
            int count;
            SDL_Window** windows = SDL_GetWindows(&count);
            Assert.Equal(1, count);
            _window = windows[0];
            SDL_free(windows);
            _windowId = SDL_GetWindowID(_window);
            _density = SDL_GetWindowPixelDensity(_window);
            Pump();
            _ = Sink.Take();
        }

        public void Pump() => Host.PumpEvents(Sink);

        public void PresentWhite()
        {
            byte[] white = new byte[640 * 480 * 2];
            Array.Fill<byte>(white, value: 0xFF);
            Host.Present(new LockedSurface { Width = 640, Height = 480, BitCount = 16, Pitch = 640 * 2, Data = white, DataIndex = 0, PixelFormatId = PixelFormat.Rgb555 });
        }

        // The size event comes into the queue behind what waits there. Some systems apply a size later.
        public void Resize()
        {
            Assert.True(SDL_SetWindowSize(_window, w: (int)MathF.Ceiling(NewWidth / _density), h: (int)MathF.Ceiling(NewHeight / _density)), userMessage: SDL_GetError());
            _ = SDL_SyncWindow(_window);
            for (int i = 0; i < 100 && Host.OutputSize != (NewWidth, NewHeight); i++)
            {
                SDL_PumpEvents();
                SDL_Delay(20);
            }

            Assert.Equal((NewWidth, NewHeight), Host.OutputSize);
        }

        public void PushFinger(SDL_EventType type, float x, float y, ulong finger = FirstFinger)
            => Push(new SDL_Event { tfinger = new SDL_TouchFingerEvent { type = type, windowID = _windowId, fingerID = (SDL_FingerID)finger, x = x, y = y } });

        public void PushMouse(SDL_EventType type, float pixelX, float pixelY)
            => Push(MouseEvent(type, pixelX, pixelY));

        /// <summary>A movement that SDL had before the size. It goes to the front of the queue.</summary>
        public void PushMouseBeforeTheSize(float pixelX, float pixelY)
        {
            const int longest = 64;
            SDL_Event* waiting = stackalloc SDL_Event[longest];
            int count = SDL_PeepEvents(waiting, numevents: longest, action: SDL_EventAction.SDL_GETEVENT, minType: 0, maxType: uint.MaxValue);
            PushMouse(SDL_EventType.SDL_EVENT_MOUSE_MOTION, pixelX, pixelY);
            Assert.Equal(count, SDL_PeepEvents(waiting, numevents: count, action: SDL_EventAction.SDL_ADDEVENT, minType: 0, maxType: uint.MaxValue));
        }

        public void PushWheel(float pixelX, float pixelY)
            => Push(new SDL_Event { wheel = new SDL_MouseWheelEvent { type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL, windowID = _windowId, y = 1, mouse_x = pixelX / _density, mouse_y = pixelY / _density } });

        public void PushPen(float pixelX, float pixelY)
            => Push(new SDL_Event { pmotion = new SDL_PenMotionEvent { type = SDL_EventType.SDL_EVENT_PEN_MOTION, windowID = _windowId, which = (SDL_PenID)1, x = pixelX / _density, y = pixelY / _density } });

        public void PushPinch(float scale, float pixelX, float pixelY)
        {
            foreach (SDL_EventType type in (SDL_EventType[])[SDL_EventType.SDL_EVENT_PINCH_BEGIN, SDL_EventType.SDL_EVENT_PINCH_UPDATE, SDL_EventType.SDL_EVENT_PINCH_END])
            {
                Push(new SDL_Event { pinch = new SDL_PinchFingerEvent { type = type, windowID = _windowId, scale = scale, focus_x = pixelX / _density, focus_y = pixelY / _density } });
            }
        }

        private SDL_Event MouseEvent(SDL_EventType type, float pixelX, float pixelY)
            => type == SDL_EventType.SDL_EVENT_MOUSE_MOTION
                ? new SDL_Event { motion = new SDL_MouseMotionEvent { type = type, windowID = _windowId, x = pixelX / _density, y = pixelY / _density } }
                : new SDL_Event { button = new SDL_MouseButtonEvent { type = type, windowID = _windowId, button = 1, down = type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, x = pixelX / _density, y = pixelY / _density } };

        private static void Push(SDL_Event sdlEvent) => Assert.True(SDL_PushEvent(&sdlEvent), userMessage: SDL_GetError());

        public void Dispose() => Host.Dispose();
    }
}

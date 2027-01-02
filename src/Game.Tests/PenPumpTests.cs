using Aow.Game.Host;
using Aow.Platform;
using SDL;
using static SDL.SDL3;

namespace Aow.Game.Tests;

[Collection("SDL window")]
public sealed class PenPumpTests
{
    [SdlWindowFact]
    public void HoverMapsOnceAndDoesNotAllowEdgeScroll()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(HoverMapsOnceAndDoesNotAllowEdgeScroll), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushPenMotion(30, 40);
        session.PushPenMouseMotion(30, 40);

        session.Pump();

        Assert.Equal([(30, 40)], session.Sink.Moves);
        Assert.True(session.Host.CursorShown);
        Assert.False(session.Host.EdgeScrollAllowed);
        Assert.Equal(ShiftStates.None, session.Sink.MoveStates[^1]);
    }

    [SdlWindowFact]
    public void AxesAndPenSideButtonsSendNoGameInputGuard()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(AxesAndPenSideButtonsSendNoGameInputGuard), output: null))
        {
            return;
        }

        using Session session = new();
        foreach (SDL_PenAxis axis in new[] { SDL_PenAxis.SDL_PEN_AXIS_PRESSURE, SDL_PenAxis.SDL_PEN_AXIS_XTILT, SDL_PenAxis.SDL_PEN_AXIS_YTILT, SDL_PenAxis.SDL_PEN_AXIS_ROTATION })
        {
            session.Push(new SDL_Event
            {
                paxis = new SDL_PenAxisEvent
                {
                    type = SDL_EventType.SDL_EVENT_PEN_AXIS,
                    timestamp = SDL_GetTicksNS(),
                    windowID = session.WindowId,
                    axis = axis,
                    x = 30,
                    y = 40,
                    value = 0.5f,
                },
            });
        }

        foreach (SDL_EventType type in new[] { SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN, SDL_EventType.SDL_EVENT_PEN_BUTTON_UP })
        {
            session.Push(new SDL_Event
            {
                pbutton = new SDL_PenButtonEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                    windowID = session.WindowId,
                    button = 2,
                    down = type == SDL_EventType.SDL_EVENT_PEN_BUTTON_DOWN,
                    x = 30,
                    y = 40,
                },
            });
        }

        session.Pump();

        Assert.Empty(session.Sink.Moves);
        Assert.Empty(session.Sink.Downs);
        Assert.Empty(session.Sink.Ups);
    }

    [SdlWindowFact]
    public void PenPointAfterAPinchedViewUsesOneTransform()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(PenPointAfterAPinchedViewUsesOneTransform), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 10, x: 0.25f, y: 0.5f);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 11, x: 0.75f, y: 0.5f);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, finger: 11, x: 1f, y: 0.5f);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_MOTION, finger: 10, x: 0f, y: 0.5f);
        session.Pump();
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, finger: 10, x: 0f, y: 0.5f);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, finger: 11, x: 1f, y: 0.5f);
        session.Pump();
        session.Sink.Moves.Clear();

        session.PushPenMotion(320, 240);
        session.Pump();

        Assert.Equal([(320, 240)], session.Sink.Moves);
    }

    [SdlWindowFact]
    public void DisplayChangesReleaseAtTheStoredPlaceAndClearPenPoints()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(DisplayChangesReleaseAtTheStoredPlaceAndClearPenPoints), output: null))
        {
            return;
        }

        foreach (SDL_EventType type in new[] { SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED, SDL_EventType.SDL_EVENT_DISPLAY_ORIENTATION, SDL_EventType.SDL_EVENT_DISPLAY_CONTENT_SCALE_CHANGED, SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED })
        {
            using Session session = new();
            session.PushPenTip(down: true, 40, 50);
            session.PushPenTip(down: false, 40, 50);
            session.Pump();
            session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
            session.Pump();
            Assert.Equal([MouseButton.Right], session.Sink.Downs);

            if (type is SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED)
            {
                session.PushWindow(type);
            }
            else
            {
                session.PushDisplay(type);
            }

            session.Pump();
            Assert.Equal([MouseButton.Right], session.Sink.Ups);
            session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
            session.Pump();
            Assert.Equal([MouseButton.Right], session.Sink.Downs);
        }
    }

    [SdlWindowFact]
    public void PenMouseMotionWithNoButtonsIsDroppedDuringARealFingerContact()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(PenMouseMotionWithNoButtonsIsDroppedDuringARealFingerContact), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 7, x: 0.5f, y: 0.5f);
        session.Pump();
        session.Sink.Moves.Clear();

        session.PushPenMouseMotion(30, 40);
        session.Pump();

        Assert.Empty(session.Sink.Moves);
    }

    [SdlWindowFact]
    public void SqueezeActionsWaitForPumpAndANewBeginHealsTheHeldState()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(SqueezeActionsWaitForPumpAndANewBeginHealsTheHeldState), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushPenTip(down: true, 40, 50);
        session.PushPenTip(down: false, 40, 50);
        session.Pump();

        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        Assert.Empty(session.Sink.Downs);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Downs);

        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        Assert.Equal([MouseButton.Right], session.Sink.Downs);
        session.Pump();
        Assert.Equal([MouseButton.Right, MouseButton.Right], session.Sink.Downs);
        Assert.Equal([MouseButton.Right], session.Sink.Ups);
        Assert.Equal(ShiftStates.Right, session.Sink.DownStates[^1]);
        Assert.Equal(ShiftStates.None, session.Sink.UpStates[^1]);
    }

    [SdlWindowFact]
    public void ProximityAndFocusLossReleaseAnActiveSqueezeOnce()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(ProximityAndFocusLossReleaseAnActiveSqueezeOnce), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushPenTip(down: true, 40, 50);
        session.PushPenTip(down: false, 40, 50);
        session.Pump();
        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Downs);

        session.Push(new SDL_Event
        {
            pproximity = new SDL_PenProximityEvent
            {
                type = SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT,
                timestamp = SDL_GetTicksNS(),
                windowID = session.WindowId,
            },
        });
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Ups);

        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.Pump();
        session.PushWindow(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        session.Pump();
        session.Pump();
        Assert.Equal([MouseButton.Right, MouseButton.Right], session.Sink.Downs);
        Assert.Equal([MouseButton.Right, MouseButton.Right], session.Sink.Ups);
    }

    [SdlWindowFact]
    public void MessageBoxReleasesSqueezeAndDropsNewActionsExceptRelease()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(MessageBoxReleasesSqueezeAndDropsNewActionsExceptRelease), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushPenTip(down: true, 40, 50);
        session.PushPenTip(down: false, 40, 50);
        session.Pump();
        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Downs);
        session.Host.MessageBoxOpening = () =>
        {
            session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
            session.Host.PencilDoubleTap(enabled: true);
            session.Host.PencilSqueeze(PencilSqueezeAction.End, enabled: true);
        };
        SdlDisplayHost.MessageBoxResultForTests = 1;
        try
        {
            int result = session.Host.ShowMessageBox(new DialogRequest("Test", Caption: "Test", Flags: 0, DefaultResult: 1));
            Assert.Equal(1, result);
        }
        finally
        {
            SdlDisplayHost.MessageBoxResultForTests = null;
            session.Host.MessageBoxOpening = null;
        }

        Assert.Equal([MouseButton.Right], session.Sink.Ups);
        Assert.Equal([MouseButton.Right], session.Sink.Downs);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Ups);
        Assert.Equal([MouseButton.Right], session.Sink.Downs);
    }

    [SdlWindowFact]
    public void EveryHoverExitRestoresThePointerOwner()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(EveryHoverExitRestoresThePointerOwner), output: null))
        {
            return;
        }

        foreach (HoverExit exit in Enum.GetValues<HoverExit>())
        {
            using Session session = new(touchIsPhone: true);
            session.Host.HasFocusForTests = true;
            session.PushPenMotion(30, 40);
            session.Pump();
            Assert.Equal((30, 40, true), session.Host.PointerPosition());
            Assert.False(session.Host.EdgeScrollAllowed);

            switch (exit)
            {
                case HoverExit.PencilHoverEnd:
                    session.Host.PencilHoverEnd();
                    break;
                case HoverExit.RealFinger:
                    session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 7, x: 40f / 640, y: 50f / 480);
                    break;
                case HoverExit.PenTip:
                    session.PushPenTip(down: true, 40, 50);
                    session.PushPenFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 1, x: 40f / 640, y: 50f / 480);
                    break;
                case HoverExit.DisplayChange:
                    session.PushWindow(SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED);
                    break;
                case HoverExit.Orientation:
                    session.PushDisplay(SDL_EventType.SDL_EVENT_DISPLAY_ORIENTATION);
                    break;
                case HoverExit.ProximityOut:
                    session.PushProximityOut();
                    break;
                case HoverExit.FocusLost:
                    session.PushWindow(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
                    break;
                default:
                    break;
            }

            session.Pump();
            (int X, int Y, bool Inside) expected = exit is HoverExit.RealFinger or HoverExit.PenTip ? (40, 50, true) : (-1, -1, false);
            Assert.Equal(expected, session.Host.PointerPosition());
            Assert.True(session.Host.EdgeScrollAllowed, userMessage: exit.ToString());
        }
    }

    [SdlWindowFact]
    public void RealMouseReturnsAfterHoverEnds()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(RealMouseReturnsAfterHoverEnds), output: null))
        {
            return;
        }

        using Session session = new();
        session.Host.HasFocusForTests = true;
        session.Host.MouseFocusForTests = true;
        session.Host.MousePositionForTests = (50, 60);
        session.PushPenMotion(30, 40);
        session.Pump();
        Assert.Equal((30, 40, true), session.Host.PointerPosition());

        session.Host.PencilHoverEnd();
        session.Pump();

        Assert.Equal((50, 60, true), session.Host.PointerPosition());
        Assert.True(session.Host.EdgeScrollAllowed);
    }

    [SdlWindowFact]
    public void MotionWithTheLiftTimestampDoesNotStartHover()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(MotionWithTheLiftTimestampDoesNotStartHover), output: null))
        {
            return;
        }

        const ulong lift = 1_000_000_000;
        using Session session = new(touchIsPhone: true);
        session.Host.HasFocusForTests = true;
        session.PushPenTip(down: true, 50, 60, timestamp: lift);
        session.PushPenTip(down: false, 50, 60, timestamp: lift);
        session.PushPenMotion(50, 60, timestamp: lift);
        session.Pump();

        Assert.Equal((-1, -1, false), session.Host.PointerPosition());
        Assert.Empty(session.Sink.Moves);

        session.PushPenMotion(30, 40, timestamp: lift + 1);
        session.Pump();
        Assert.Equal((30, 40, true), session.Host.PointerPosition());
        Assert.Equal([(30, 40)], session.Sink.Moves);
    }

    [SdlWindowFact]
    public void MessageBoxRowReleasesOnlyThePenOwner()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(MessageBoxRowReleasesOnlyThePenOwner), output: null))
        {
            return;
        }

        using Session session = new(touchIsPhone: true);
        session.PushPenTip(down: true, 40, 50);
        session.PushPenTip(down: false, 40, 50);
        session.Pump();
        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.Pump();
        session.PushMouseButton(down: true, 20, 30);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 7, x: 0.5f, y: 0.5f);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Downs);

        SdlDisplayHost.MessageBoxResultForTests = 1;
        try
        {
            _ = session.Host.ShowMessageBox(new DialogRequest("Test", Caption: "Test", Flags: 0, DefaultResult: 1));
        }
        finally
        {
            SdlDisplayHost.MessageBoxResultForTests = null;
        }

        session.PushMouseButton(down: false, 20, 30);
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_UP, finger: 7, x: 0.5f, y: 0.5f);
        session.Pump();

        Assert.Equal([MouseButton.Right], session.Sink.Downs.Where(button => button == MouseButton.Right).ToArray());
        Assert.Equal([MouseButton.Right], session.Sink.Ups.Where(button => button == MouseButton.Right).ToArray());
    }

    [SdlWindowFact]
    public void MessageBoxAllowsHoverAndContactEnds()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(MessageBoxAllowsHoverAndContactEnds), output: null))
        {
            return;
        }

        foreach (ModalEnd end in Enum.GetValues<ModalEnd>())
        {
            using Session session = new(touchIsPhone: true);
            session.PushPenMotion(30, 40);
            session.Pump();
            Assert.Equal((30, 40, true), session.Host.PointerPosition());
            session.Host.MessageBoxOpening = () =>
            {
                switch (end)
                {
                    case ModalEnd.HoverEnd:
                        session.Host.PencilHoverEnd();
                        break;
                    case ModalEnd.ProximityOut:
                        session.PushProximityOut();
                        break;
                    case ModalEnd.FingerTakeover:
                        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 7, x: 0.5f, y: 0.5f);
                        break;
                    default:
                        break;
                }
            };
            SdlDisplayHost.MessageBoxResultForTests = 1;
            try
            {
                _ = session.Host.ShowMessageBox(new DialogRequest("Test", Caption: "Test", Flags: 0, DefaultResult: 1));
            }
            finally
            {
                SdlDisplayHost.MessageBoxResultForTests = null;
                session.Host.MessageBoxOpening = null;
            }

            session.Pump();
            (int X, int Y, bool Inside) expected = end == ModalEnd.FingerTakeover ? (320, 240, true) : (-1, -1, false);
            Assert.Equal(expected, session.Host.PointerPosition());
            Assert.True(session.Host.EdgeScrollAllowed);
        }
    }

    private enum ModalEnd
    {
        HoverEnd,
        ProximityOut,
        FingerTakeover,
    }

    [SdlWindowFact]
    public void ZeroTimestampLiftDoesNotBlockLaterHover()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(ZeroTimestampLiftDoesNotBlockLaterHover), output: null))
        {
            return;
        }

        using Session session = new(touchIsPhone: true);
        session.PushPenTip(down: true, 50, 60, timestamp: 0);
        session.PushPenTip(down: false, 50, 60, timestamp: 0);
        session.PushPenMotion(30, 40, timestamp: 0);
        session.Pump();

        Assert.Equal((30, 40, true), session.Host.PointerPosition());
        Assert.Equal([(30, 40)], session.Sink.Moves);
    }

    [SdlWindowFact]
    public void NonzeroLiftSuppressesOnlyOneMotion()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(NonzeroLiftSuppressesOnlyOneMotion), output: null))
        {
            return;
        }

        const ulong lift = 1_000_000_000;
        using Session session = new(touchIsPhone: true);
        session.PushPenTip(down: true, 50, 60, timestamp: lift);
        session.PushPenTip(down: false, 50, 60, timestamp: lift);
        session.PushPenMotion(50, 60, timestamp: lift);
        session.PushPenMotion(30, 40, timestamp: lift);
        session.PushPenMotion(35, 45, timestamp: lift + 1);
        session.Pump();

        Assert.Equal([(30, 40), (35, 45)], session.Sink.Moves);
    }

    [SdlWindowFact]
    public void QueuedFocusLossDropsBeginBeforeItCanPress()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(QueuedFocusLossDropsBeginBeforeItCanPress), output: null))
        {
            return;
        }

        using Session session = new();
        session.PushPenTip(down: true, 40, 50);
        session.PushPenTip(down: false, 40, 50);
        session.Pump();
        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.PushWindow(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);

        session.Pump();

        Assert.Empty(session.Sink.Downs);
    }

    [SdlWindowFact]
    public void OnlyTheActivePenControlsHoverAndSqueeze()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(OnlyTheActivePenControlsHoverAndSqueeze), output: null))
        {
            return;
        }

        using Session session = new(touchIsPhone: true);
        session.PushPenMotion(30, 40, pen: 1);
        session.PushPenMotion(80, 90, pen: 2);
        session.Pump();
        Assert.Equal((30, 40, true), session.Host.PointerPosition());

        session.PushProximityOut(pen: 2);
        session.Pump();
        Assert.Equal((30, 40, true), session.Host.PointerPosition());
        session.PushProximityOut(pen: 1);
        session.Pump();
        Assert.Equal((-1, -1, false), session.Host.PointerPosition());
    }

    [SdlWindowFact]
    public void RemovedMouseDoesNotBlockTheNextLongFingerPress()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(RemovedMouseDoesNotBlockTheNextLongFingerPress), output: null))
        {
            return;
        }

        using Session session = new(touchIsPhone: true);
        SdlDisplayHost.HasMouseForTests = false;
        session.PushMouseButton(down: true, 20, 30);
        session.PushMouseRemoved();
        session.PushFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 7, x: 0.5f, y: 0.5f);
        session.Pump();

        Assert.Equal([MouseButton.Right], session.Sink.Downs);
    }

    [SdlWindowFact]
    public void SilentPenReplacementCancelsOldStateBeforeTheNewTip()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(SilentPenReplacementCancelsOldStateBeforeTheNewTip), output: null))
        {
            return;
        }

        using Session session = new(touchIsPhone: true);
        session.PushPenMotion(30, 40, pen: 1);
        session.Pump();
        session.Host.PencilSqueeze(PencilSqueezeAction.Begin, enabled: true);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Downs);

        session.PushPenTip(down: true, 40, 50, pen: 2);
        session.Pump();
        Assert.Equal([MouseButton.Right], session.Sink.Ups);
        session.PushPenFinger(SDL_EventType.SDL_EVENT_FINGER_DOWN, finger: 1, x: 60f / 640, y: 70f / 480);
        session.PushPenMotion(60, 70, pen: 2);
        session.Pump();
        Assert.Equal((60, 70, true), session.Host.PointerPosition());
    }

    private enum HoverExit
    {
        PencilHoverEnd,
        RealFinger,
        PenTip,
        DisplayChange,
        Orientation,
        ProximityOut,
        FocusLost,
    }

    private sealed class Sink : IDisplayEvents
    {
        public List<(int X, int Y)> Moves { get; } = [];
        public List<MouseButton> Downs { get; } = [];
        public List<MouseButton> Ups { get; } = [];
        public List<ShiftStates> DownStates { get; } = [];
        public List<ShiftStates> UpStates { get; } = [];
        public List<ShiftStates> MoveStates { get; } = [];

        public void MouseMove(ShiftStates shift, int x, int y)
        {
            MoveStates.Add(shift);
            Moves.Add((x, y));
        }

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y)
        {
            DownStates.Add(shift);
            Downs.Add(button);
        }

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y)
        {
            UpStates.Add(shift);
            Ups.Add(button);
        }
    }

    private sealed unsafe class Session : IDisposable
    {
        public Session(bool touchIsPhone = false)
        {
            SdlDisplayHost.TouchIsPhoneForTests = touchIsPhone;
            Host = new SdlDisplayHost("OpenAoW test", hidden: true) { VSync = false, HasFocusForTests = true };
            int count;
            SDL_Window** windows = SDL_GetWindows(&count);
            try
            {
                Assert.Equal(1, count);
                WindowId = SDL_GetWindowID(windows[0]);
            }
            finally
            {
                SDL_free(windows);
            }

            Pump();
            Sink.Moves.Clear();
        }

        public SdlDisplayHost Host { get; }
        public SDL_WindowID WindowId { get; }
        public Sink Sink { get; } = new();

        public void Pump() => Host.PumpEvents(Sink);

        public void Push(SDL_Event sdlEvent) => Assert.True(SDL_PushEvent(&sdlEvent), userMessage: SDL_GetError());

        public void PushPenMotion(float x, float y, ulong? timestamp = null, uint pen = 0)
        {
            Push(new SDL_Event
            {
                pmotion = new SDL_PenMotionEvent
                {
                    type = SDL_EventType.SDL_EVENT_PEN_MOTION,
                    timestamp = timestamp ?? SDL_GetTicksNS(),
                    windowID = WindowId,
                    which = (SDL_PenID)pen,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushPenMouseMotion(float x, float y)
        {
            Push(new SDL_Event
            {
                motion = new SDL_MouseMotionEvent
                {
                    type = SDL_EventType.SDL_EVENT_MOUSE_MOTION,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                    which = SDL_PEN_MOUSEID,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushPenTip(bool down, float x, float y, ulong? timestamp = null, uint pen = 0)
        {
            Push(new SDL_Event
            {
                ptouch = new SDL_PenTouchEvent
                {
                    type = down ? SDL_EventType.SDL_EVENT_PEN_DOWN : SDL_EventType.SDL_EVENT_PEN_UP,
                    timestamp = timestamp ?? SDL_GetTicksNS(),
                    windowID = WindowId,
                    which = (SDL_PenID)pen,
                    down = down,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushMouseButton(bool down, float x, float y)
        {
            Push(new SDL_Event
            {
                button = new SDL_MouseButtonEvent
                {
                    type = down ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                    button = 3,
                    down = down,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushMouseRemoved()
        {
            Push(new SDL_Event
            {
                common = new SDL_CommonEvent
                {
                    type = (uint)SDL_EventType.SDL_EVENT_MOUSE_REMOVED,
                    timestamp = SDL_GetTicksNS(),
                },
            });
        }

        public void PushFinger(SDL_EventType type, ulong finger, float x, float y)
        {
            Push(new SDL_Event
            {
                tfinger = new SDL_TouchFingerEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                    fingerID = (SDL_FingerID)finger,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushPenFinger(SDL_EventType type, ulong finger, float x, float y)
        {
            Push(new SDL_Event
            {
                tfinger = new SDL_TouchFingerEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                    touchID = SDL_PEN_TOUCHID,
                    fingerID = (SDL_FingerID)finger,
                    x = x,
                    y = y,
                },
            });
        }

        public void PushProximityOut(uint pen = 0)
        {
            Push(new SDL_Event
            {
                pproximity = new SDL_PenProximityEvent
                {
                    type = SDL_EventType.SDL_EVENT_PEN_PROXIMITY_OUT,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                    which = (SDL_PenID)pen,
                },
            });
        }

        public void PushWindow(SDL_EventType type)
        {
            Push(new SDL_Event
            {
                window = new SDL_WindowEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                    windowID = WindowId,
                },
            });
        }

        public void PushDisplay(SDL_EventType type)
        {
            Push(new SDL_Event
            {
                display = new SDL_DisplayEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                },
            });
        }

        public void Dispose() => Host.Dispose();
    }
}

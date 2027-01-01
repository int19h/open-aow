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
        session.Push(new SDL_Event
        {
            pmotion = new SDL_PenMotionEvent
            {
                type = SDL_EventType.SDL_EVENT_PEN_MOTION,
                timestamp = SDL_GetTicksNS(),
                windowID = session.WindowId,
                x = 30,
                y = 40,
            },
        });
        session.Push(new SDL_Event
        {
            motion = new SDL_MouseMotionEvent
            {
                type = SDL_EventType.SDL_EVENT_MOUSE_MOTION,
                timestamp = SDL_GetTicksNS(),
                windowID = session.WindowId,
                which = SDL_PEN_MOUSEID,
                x = 30,
                y = 40,
            },
        });

        session.Pump();

        Assert.Equal([(30, 40)], session.Sink.Moves);
        Assert.True(session.Host.CursorShown);
        Assert.False(session.Host.EdgeScrollAllowed);
    }

    [SdlWindowFact]
    public void AxesAndPenSideButtonsSendNoGameInput()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(AxesAndPenSideButtonsSendNoGameInput), output: null))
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
    public void ProximityAndFocusLossReleaseAnActiveSqueezeOnce()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PenPumpTests), methodName: nameof(ProximityAndFocusLossReleaseAnActiveSqueezeOnce), output: null))
        {
            return;
        }

        using Session session = new();
        foreach (SDL_EventType type in new[] { SDL_EventType.SDL_EVENT_PEN_DOWN, SDL_EventType.SDL_EVENT_PEN_UP })
        {
            session.Push(new SDL_Event
            {
                ptouch = new SDL_PenTouchEvent
                {
                    type = type,
                    timestamp = SDL_GetTicksNS(),
                    windowID = session.WindowId,
                    down = type == SDL_EventType.SDL_EVENT_PEN_DOWN,
                    x = 40,
                    y = 50,
                },
            });
        }

        session.Pump();
        session.Host.PencilSqueeze(down: true, enabled: true);
        session.Host.PencilSqueeze(down: true, enabled: true);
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

        session.Host.PencilSqueeze(down: true, enabled: true);
        session.Push(new SDL_Event
        {
            window = new SDL_WindowEvent
            {
                type = SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST,
                timestamp = SDL_GetTicksNS(),
                windowID = session.WindowId,
            },
        });
        session.Pump();
        session.Pump();
        Assert.Equal([MouseButton.Right, MouseButton.Right], session.Sink.Downs);
        Assert.Equal([MouseButton.Right, MouseButton.Right], session.Sink.Ups);
    }

    private sealed class Sink : IDisplayEvents
    {
        public List<(int X, int Y)> Moves { get; } = [];
        public List<MouseButton> Downs { get; } = [];
        public List<MouseButton> Ups { get; } = [];

        public void MouseMove(ShiftStates shift, int x, int y) => Moves.Add((x, y));

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) => Downs.Add(button);

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => Ups.Add(button);
    }

    private sealed unsafe class Session : IDisposable
    {
        public Session()
        {
            Host = new SdlDisplayHost("OpenAoW test", hidden: true) { VSync = false };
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

        public void Dispose() => Host.Dispose();
    }
}

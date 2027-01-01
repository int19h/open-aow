using Aow.Game.Host;
using Aow.Platform;
using SDL;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 721. A finger event that is still in the queue is judged by its own time. A finger that
/// is still down after the drain is judged by the present time. The window is hidden.
/// </summary>
[Collection("SDL window")]
public sealed class TouchPumpTests
{
    /// <summary>The value that the test sets first is the default of SDL on iOS and Android.</summary>
    [SdlWindowFact]
    public void AClickOfAMouseMakesNoFinger()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(AClickOfAMouseMakesNoFinger), output: null))
        {
            return;
        }

        Assert.True(SDL_SetHint(SDL_HINT_MOUSE_TOUCH_EVENTS, "1"));
        using Session session = new();
        Assert.Equal("0", SDL_GetHint(SDL_HINT_MOUSE_TOUCH_EVENTS));
    }

    [SdlWindowFact]
    public void ALiftBeforeTheHoldLimitStaysATapWhenThePumpIsLate()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(ALiftBeforeTheHoldLimitStaysATapWhenThePumpIsLate), output: null))
        {
            return;
        }

        using Session session = new();
        ulong start = Milliseconds();
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: start);
        session.Pump();
        Assert.True(Milliseconds() < start + TouchGestures.HoldMilliseconds, userMessage: "The first pump crossed the hold limit.");
        Assert.Equal("", session.Buttons.Take());
        WaitUntil(start + 456);
        session.Push(SDL_EventType.SDL_EVENT_FINGER_UP, milliseconds: start + 445);
        session.Pump();
        Assert.Equal("down Left", session.Buttons.Take());
        session.Pump();
        Assert.Equal("up Left", session.Buttons.Take());
    }

    [SdlWindowFact]
    public void ALiftAtTheHoldLimitInTheSameDrainAsThePressIsAHold()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(ALiftAtTheHoldLimitInTheSameDrainAsThePressIsAHold), output: null))
        {
            return;
        }

        using Session session = new();
        ulong start = Milliseconds();
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: start);
        session.Push(SDL_EventType.SDL_EVENT_FINGER_UP, milliseconds: start + TouchGestures.HoldMilliseconds + 50);
        session.Pump();
        Assert.Equal("down Right|up Right", session.Buttons.Take());
    }

    [SdlWindowFact]
    public void ACancelJustBeforeTheHoldLimitClicksNothing()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(ACancelJustBeforeTheHoldLimitClicksNothing), output: null))
        {
            return;
        }

        using Session session = new();
        ulong start = Milliseconds();
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: start);
        session.Pump();
        Assert.True(Milliseconds() < start + TouchGestures.HoldMilliseconds, userMessage: "The first pump crossed the hold limit.");
        Assert.Equal("", session.Buttons.Take());
        WaitUntil(start + TouchGestures.HoldMilliseconds + 6);
        session.Push(SDL_EventType.SDL_EVENT_FINGER_CANCELED, milliseconds: start + TouchGestures.HoldMilliseconds - 1);
        session.Pump();
        Assert.Equal("", session.Buttons.Take());
    }

    [SdlWindowFact]
    public void AMoveJustBeforeTheHoldLimitDragsWithTheLeftButton()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(AMoveJustBeforeTheHoldLimitDragsWithTheLeftButton), output: null))
        {
            return;
        }

        using Session session = new();
        ulong start = Milliseconds();
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: start);
        session.Pump();
        Assert.True(Milliseconds() < start + TouchGestures.HoldMilliseconds, userMessage: "The first pump crossed the hold limit.");
        Assert.Equal("", session.Buttons.Take());
        WaitUntil(start + TouchGestures.HoldMilliseconds + 6);
        session.Push(SDL_EventType.SDL_EVENT_FINGER_MOTION, milliseconds: start + TouchGestures.HoldMilliseconds - 1, x: 0.85f);
        session.Pump();
        Assert.Equal("down Left", session.Buttons.Take());
    }

    [SdlWindowFact]
    public void AFingerStillDownAfterTheDrainHoldsAtThePresentTime()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(AFingerStillDownAfterTheDrainHoldsAtThePresentTime), output: null))
        {
            return;
        }

        using Session session = new();
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: ClockPast(1_000) - 500);
        session.Pump();
        Assert.Equal("down Right", session.Buttons.Take());
    }

    [SdlWindowFact]
    public void AFingerHeldAtTheEdgeOfTheViewScrollsAndClicksNothing()
    {
        if (SdlWindowTestHost.Dispatch(typeof(TouchPumpTests), methodName: nameof(AFingerHeldAtTheEdgeOfTheViewScrollsAndClicksNothing), output: null))
        {
            return;
        }

        using Session session = new();
        ulong start = ClockPast(1_000) - 500;
        session.Push(SDL_EventType.SDL_EVENT_FINGER_DOWN, milliseconds: start, x: 0);
        session.Pump();
        session.Pump();
        Assert.True(session.Buttons.LastMoveX is int edge && edge <= 1, userMessage: $"The finger is not at the edge (x {session.Buttons.LastMoveX}).");
        Assert.Equal("", session.Buttons.Take());
        session.Push(SDL_EventType.SDL_EVENT_FINGER_UP, milliseconds: start + TouchGestures.HoldMilliseconds + 50, x: 0);
        session.Pump();
        Assert.Equal("", session.Buttons.Take());
    }

    // The SDL clock starts with the process. A stamp before that wraps, so this waits out the first second.
    private static void WaitUntil(ulong milliseconds)
    {
        while (Milliseconds() < milliseconds)
        {
            Thread.Sleep(1);
        }
    }

    private static ulong ClockPast(ulong milliseconds)
    {
        ulong now;
        while ((now = Milliseconds()) < milliseconds)
        {
            Thread.Sleep(1);
        }

        return now;
    }

    private static ulong Milliseconds() => SDL_GetTicksNS() / 1_000_000;

    private sealed class Buttons : IDisplayEvents
    {
        private readonly List<string> _calls = [];

        public int? LastMoveX { get; private set; }

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"down {button}");

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"up {button}");

        public void MouseMove(ShiftStates shift, int x, int y) => LastMoveX = x;

        public string Take()
        {
            string calls = string.Join('|', values: _calls);
            _calls.Clear();
            return calls;
        }
    }

    private sealed unsafe class Session : IDisposable
    {
        private readonly SdlDisplayHost _host = new("OpenAoW test", hidden: true) { VSync = false };

        public Buttons Buttons { get; } = new();

        public Session()
        {
            _host.PumpEvents(Buttons);
            _ = Buttons.Take();
        }

        public void Pump() => _host.PumpEvents(Buttons);

        public void Push(SDL_EventType type, ulong milliseconds, float x = 0.5f, float y = 0.5f)
        {
            int count;
            SDL_Window** windows = SDL_GetWindows(&count);
            try
            {
                Assert.Equal(1, count);
                SDL_WindowID id = SDL_GetWindowID(windows[0]);
                SDL_Event finger = new()
                {
                    tfinger = new SDL_TouchFingerEvent
                    {
                        type = type,
                        timestamp = milliseconds * 1_000_000,
                        windowID = id,
                        fingerID = (SDL_FingerID)7,
                        x = x,
                        y = y,
                    },
                };
                Assert.True(SDL_PushEvent(&finger), userMessage: SDL_GetError());
            }
            finally
            {
                SDL_free(windows);
            }
        }

        public void Dispose() => _host.Dispose();
    }
}

using Aow.Game.Host;
using Aow.Platform;
using SDL;
using Xunit.Abstractions;
using static SDL.SDL3;

namespace Aow.Game.Tests;

[Collection("SDL window")]
public sealed class SessionEndTests(ITestOutputHelper output)
{
    [SdlWindowFact]
    public void ASessionQuitSkipsTheQuestionAndWritesOnce()
    {
        if (SdlWindowTestHost.Dispatch(typeof(SessionEndTests), methodName: nameof(ASessionQuitSkipsTheQuestionAndWritesOnce), output: output))
        {
            return;
        }

        Func<SdlDisplayHost, Action, ISessionEndSource> previous = SessionEndSource.FactoryForTests;
        SessionEndSource.ManualSource manual = new();
        SessionEndSource.FactoryForTests = (_, _) => manual;
        try
        {
            int saves = 0, closes = 0;
            using SdlDisplayHost host = new("OpenAoW test", hidden: true)
            {
                Suspending = () => saves++,
                SessionEnded = () => closes++,
            };
            Sink sink = new();
            host.PumpEvents(sink);
            SendQuit();
            host.PumpEvents(sink);
            Assert.Equal(0, saves);
            Assert.Equal(1, sink.Questions);

            manual.End();
            SendQuit();
            host.PumpEvents(sink);
            Assert.Equal(1, saves);
            Assert.Equal(1, closes);
            Assert.Equal(1, sink.Questions);
            Assert.True(host.IsClosed);
            SendQuit();
            host.PumpEvents(sink);
            Assert.Equal(1, saves);
        }
        finally
        {
            SessionEndSource.FactoryForTests = previous;
        }
    }

    [SdlWindowFact]
    public unsafe void WindowsEndSessionMessagesReachOnlyThisHiddenWindow()
    {
        if (SdlWindowTestHost.Dispatch(typeof(SessionEndTests), methodName: nameof(WindowsEndSessionMessagesReachOnlyThisHiddenWindow), output: output))
        {
            return;
        }
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        int saves = 0, closes = 0;
        using SdlDisplayHost host = new("OpenAoW test", hidden: true)
        {
            Suspending = () => saves++,
            SessionEnded = () => closes++,
        };
        nint window = SDL_GetPointerProperty(SDL_GetWindowProperties(host.WindowForSessionEnd), name: SDL_PROP_WINDOW_WIN32_HWND_POINTER, default_value: 0);
        Assert.NotEqual(0, window);

        Assert.Equal(1, SdlWindowTestHost.SendSessionMessage(window, message: 0x0011, wParam: 0));
        Assert.Equal(1, saves);
        Assert.Equal(1, closes);
        Assert.True(host.IsClosed);
        Assert.Equal(0, SdlWindowTestHost.SendSessionMessage(window, message: 0x0016, wParam: 1));
        Assert.Equal(1, saves);
        Assert.Equal(1, closes);
    }

    private static unsafe void SendQuit()
    {
        SDL_Event quit = new() { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
        Assert.True(SDL_PushEvent(&quit), userMessage: SDL_GetError());
    }

    private sealed class Sink : IDisplayEvents
    {
        public int Questions { get; private set; }

        public bool CloseRequested()
        {
            Questions++;
            return false;
        }

        public void MouseMove(ShiftStates shift, int x, int y) { }

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) { }

        public void Pan(int x, int y) { }

        public void MouseWheel(int steps, ShiftStates shift, int x, int y) { }

        public FingerDrag DragAt(int x, int y) => default;
    }
}

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform;

internal interface ISessionEndSource : IDisposable
{
    bool IsEnding { get; }

    void Cancel();
}

internal static unsafe class SessionEndSource
{
    internal static Func<nint, Action, Action, ISessionEndSource> FactoryForTests { get; set; } = Create;

    internal static ISessionEndSource Create(nint nativeWindow, Action save, Action end)
        => OperatingSystem.IsWindows() ? new WindowsSource(nativeWindow, save, end)
            : OperatingSystem.IsMacOS() ? new MacSource(end)
            : OperatingSystem.IsLinux() ? new LinuxSource(end)
            : new ManualSource();

    internal sealed class ManualSource : ISessionEndSource
    {
        public bool IsEnding { get; private set; }

        public void End() => IsEnding = true;

        public void Cancel() => IsEnding = false;

        public void Dispose() { }
    }

    private sealed class LinuxSource : ISessionEndSource
    {
        private readonly PosixSignalRegistration _registration;
        private volatile bool _ending;

        internal LinuxSource(Action end)
        {
            _ = end;
            _registration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                _ending = true;
                context.Cancel = true;
                SDL_Event quit = new() { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
                _ = SDL_PushEvent(&quit);
            });
        }

        public bool IsEnding => _ending;

        public void Cancel() { }

        public void Dispose() => _registration.Dispose();
    }

    private sealed class WindowsSource : ISessionEndSource
    {
        private const uint QueryEndSession = 0x0011, EndSession = 0x0016;
        private static WindowsSource? s_active;
        private readonly nint _window;
        private readonly nint _previous;
        private readonly Action _save;
        private readonly Action _end;

        internal WindowsSource(nint nativeWindow, Action save, Action end)
        {
            _save = save;
            _end = end;
            _window = nativeWindow;
            if (_window == 0)
            {
                throw new InvalidOperationException("SDL did not supply the Win32 window handle.");
            }
            s_active = this;
            _previous = SetWindowLongPtr(_window, index: -4, value: (nint)(delegate* unmanaged[Cdecl]<nint, uint, nuint, nint, nint>)&WindowProcedure);
        }

        public bool IsEnding { get; private set; }

        public void Cancel() => IsEnding = false;

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
        {
            if (s_active is { } source)
            {
                if (message == QueryEndSession)
                {
                    source.IsEnding = true;
                    source._save();
                    return 1;
                }
                if (message == EndSession)
                {
                    if (wParam != 0)
                    {
                        source.IsEnding = true;
                        source._end();
                    }
                    else
                    {
                        source.Cancel();
                    }
                    return 0;
                }
                return CallWindowProc(source._previous, window, message, wParam, lParam);
            }
            return DefWindowProc(window, message, wParam, lParam);
        }

        public void Dispose()
        {
            _ = SetWindowLongPtr(_window, index: -4, value: _previous);
            s_active = null;
        }

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern nint SetWindowLongPtr(nint window, int index, nint value);
        [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
        private static extern nint CallWindowProc(nint previous, nint window, uint message, nuint wParam, nint lParam);
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
        private static extern nint DefWindowProc(nint window, uint message, nuint wParam, nint lParam);
    }

    private sealed class MacSource : ISessionEndSource
    {
        private static GCHandle s_active;
        private readonly nint _center;
        private readonly nint _observer;
        private readonly nint _name;
        private nint _observerClass;
        private long _powerOffDeadline;

        internal MacSource(Action end)
        {
            _ = end;
            s_active = GCHandle.Alloc(this);
            nint workspace = Send(GetClass("NSWorkspace"), selector: Selector("sharedWorkspace"));
            _center = Send(workspace, selector: Selector("notificationCenter"));
            _observerClass = AllocateClass(GetClass("NSObject"), name: "OpenAoWSessionEndObserver", extraBytes: 0);
            _ = AddMethod(_observerClass, selector: Selector("openAoWWillPowerOff:"), implementation: (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&WillPowerOff, types: "v@:@");
            _observer = Send(Send(_observerClass, selector: Selector("alloc")), selector: Selector("init"));
            nint text = Marshal.StringToCoTaskMemUTF8("NSWorkspaceWillPowerOffNotification");
            try
            {
                _name = Send(GetClass("NSString"), selector: Selector("stringWithUTF8String:"), first: text);
            }
            finally
            {
                Marshal.FreeCoTaskMem(text);
            }
            _ = Send(_center, selector: Selector("addObserver:selector:name:object:"), first: _observer, second: Selector("openAoWWillPowerOff:"), third: _name, fourth: 0);
        }

        public bool IsEnding => _powerOffDeadline > Stopwatch.GetTimestamp();

        public void Cancel() => _powerOffDeadline = 0;

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static void WillPowerOff(nint self, nint selector, nint notification)
        {
            if (s_active.IsAllocated && s_active.Target is MacSource source)
            {
                source._powerOffDeadline = Stopwatch.GetTimestamp() + (5 * Stopwatch.Frequency);
            }
        }

        public void Dispose()
        {
            if (_observer != 0)
            {
                _ = Send(_center, selector: Selector("removeObserver:name:object:"), first: _observer, second: _name, third: 0);
                _ = Send(_observer, selector: Selector("release"));
            }
            if (_observerClass != 0)
            {
                DisposeClass(_observerClass);
                _observerClass = 0;
            }
            Cancel();
            if (s_active.IsAllocated)
            {
                s_active.Free();
            }
        }

        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_getClass")]
        private static extern nint GetClass(string name);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "sel_registerName")]
        private static extern nint Selector(string name);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern nint Send(nint receiver, nint selector);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern nint Send(nint receiver, nint selector, nint first);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern nint Send(nint receiver, nint selector, nint first, nint second, nint third);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern nint Send(nint receiver, nint selector, nint first, nint second, nint third, nint fourth);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_allocateClassPair")]
        private static extern nint AllocateClass(nint superclass, string name, nuint extraBytes);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "class_addMethod")]
        private static extern bool AddMethod(nint type, nint selector, nint implementation, string types);
        [DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_disposeClassPair")]
        private static extern void DisposeClass(nint type);
    }
}

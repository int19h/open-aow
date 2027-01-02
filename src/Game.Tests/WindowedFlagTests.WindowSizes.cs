using System.Text.Json;
using Aow.Game.Host;
using Aow.Game.UI.Controls;
using Aow.Platform;
using SDL;
using static SDL.SDL3;

namespace Aow.Game.Tests;

public sealed partial class WindowedFlagRunTests
{
    [InstalledSdlWindowFact]
    public void WindowSizesSurviveRestart()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(WindowSizesSurviveRestart), output: null))
        {
            return;
        }

        RestartCase(name: "none", seed: directory => Seed(directory, displayMode: 0), expected: (640, 480));
        RestartCase(name: "legacy-window", seed: directory => Seed(directory, displayMode: 0, width: 800, height: 600), expected: (800, 600));
        RestartCase(name: "legacy-full", seed: directory => Seed(directory, displayMode: 1, width: 1_920, height: 1_080), expected: null, play: (_, host) =>
        {
            Assert.True(host.Display.Fullscreen);
            (int desktopWidth, int desktopHeight) = host.Display.DesktopSize;
            int expectedScale = VideoScale.FromLegacySize(1_920, 1_080, desktopWidth, desktopHeight, 640, 480, fullscreen: true).Scale;
            Assert.Equal(expectedScale, host.Display.RequestedScale);
        });
        RestartCase(name: "scale-and-size", seed: directory =>
        {
            Seed(directory, displayMode: 0, scale: 2);
            WritePosition(directory, value: "0,0,800,600");
        }, expected: null, play: (_, _) =>
        {
            (int minimumWidth, int minimumHeight) = FittedMinimumWindowSize(requested: 2);
            Assert.Equal((Math.Max(800, minimumWidth), Math.Max(600, minimumHeight)), WindowPixelSize());
        });
        RestartCase(name: "scale-without-size", seed: directory => Seed(directory, displayMode: 0, scale: 2), expected: null,
            play: (_, _) => Assert.Equal(FittedMinimumWindowSize(requested: 2), WindowPixelSize()));
        RestartCase(name: "damaged-size", seed: directory =>
        {
            Seed(directory, displayMode: 0, scale: 1);
            WritePosition(directory, value: "0,0,-1,-1");
        }, expected: (640, 480));
        RestartCase(name: "pulled", seed: directory => Seed(directory, displayMode: 0), expected: (1_000, 700), firstPlay: (form, host) => ResizeOutput(form, host, width: 1_000, height: 700));
        RestartCase(name: "fullscreen-return", seed: directory => Seed(directory, displayMode: 0, width: 800, height: 600), expected: (800, 600), firstPlay: (form, host) =>
        {
            form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
            form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
        });
        OversizedWindowIsLimited();
        ForcedScaleDoesNotStoreAWindowSize();
        MaximizedWindowReturnsMaximized();
    }

    private static void RestartCase(string name, Action<string> seed, (int Width, int Height)? expected, Action<MainForm, SdlHost>? play = null, Action<MainForm, SdlHost>? firstPlay = null, bool? fullscreen = null)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory($"openaow-815-restart-{name}-");
        try
        {
            seed(user.FullName);
            (int Width, int Height) first = Start(user.FullName, fullscreen: fullscreen, play: firstPlay ?? play);
            (int Width, int Height) second = Start(user.FullName, fullscreen: fullscreen, play: play);
            if (expected is { } size)
            {
                Assert.Equal(size, first);
                Assert.Equal(size, second);
            }
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static void OversizedWindowIsLimited()
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-restart-large-");
        try
        {
            Seed(user.FullName, displayMode: 0, scale: 1);
            WritePosition(user.FullName, value: "0,0,10000,10000");
            (int Width, int Height) usable = default;
            (int Width, int Height) first = Start(user.FullName, play: (_, _) => usable = UsableOutputSize());
            (int Width, int Height) second = Start(user.FullName);
            Assert.Equal(usable, first);
            Assert.Equal(first, second);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static void ForcedScaleDoesNotStoreAWindowSize()
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-restart-forced-");
        try
        {
            Seed(user.FullName, displayMode: 0, scale: 1);
            _ = Start(user.FullName, scale: 2, scaleForced: true,
                play: (_, _) => Assert.Equal(FittedMinimumWindowSize(requested: 2), WindowPixelSize()));
            Assert.Null(ReadSetting(user.FullName, key: "Workspace/Main Window Position"));
            Assert.Equal((640, 480), Start(user.FullName));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static void MaximizedWindowReturnsMaximized()
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-restart-maximized-");
        try
        {
            Seed(user.FullName, displayMode: 0);
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\Workspace\Main Window State", value: 2);
            Assert.Equal((640, 480), Start(user.FullName, play: (_, _) => AssertMaximized()));
            Assert.Equal(2, Assert.IsType<int>(ReadSetting(user.FullName, key: "Workspace/Main Window State")));
            Assert.Equal((640, 480), Start(user.FullName, play: (_, _) => AssertMaximized()));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void MobileIgnoresLegacyScaleAndStoresNoChoice()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(MobileIgnoresLegacyScaleAndStoresNoChoice), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-mobile-");
        try
        {
            Seed(user.FullName, displayMode: 0, width: 1_920, height: 1_080);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 3, fullscreen: false, hidden: true, dialogs: new QuietDialogs(), vsync: false,
                minimumImage: (640, 320), fullscreenCapability: FullscreenCapability.Hidden))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display);
                Assert.Equal(3, host.Display.RequestedScale);
            }

            Assert.Null(ReadSetting(user.FullName, key: "Video/Scale"));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void DefaultStartStoresNoVideoChoices()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(DefaultStartStoresNoVideoChoices), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-default-");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, dialogs: new QuietDialogs(), vsync: false))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display);
            }

            Assert.Null(ReadSetting(user.FullName, key: "Video/Display Mode"));
            Assert.Null(ReadSetting(user.FullName, key: "Video/Scale"));
            Assert.Null(ReadSetting(user.FullName, key: "Video/Large Title Screen"));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void MobileStoredScaleSurvivesRestart()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(MobileStoredScaleSurvivesRestart), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-mobile-stored-");
        try
        {
            Seed(user.FullName, displayMode: 0, scale: 3);
            Assert.Equal(3, StartMobile(user.FullName));
            Assert.Equal(3, StartMobile(user.FullName));
            Assert.Equal(3, ReadSetting(user.FullName, key: "Video/Scale"));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public unsafe void ClosedMinimizedDoesNotReturnMinimized()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(ClosedMinimizedDoesNotReturnMinimized), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-minimized-");
        try
        {
            Seed(user.FullName, displayMode: 0);
            _ = Start(user.FullName, play: (_, _) =>
            {
                Assert.True(SDL_MaximizeWindow(SdlWindow()), userMessage: SDL_GetError());
                Assert.True(SDL_MinimizeWindow(SdlWindow()), userMessage: SDL_GetError());
            });
            Assert.NotEqual(1, ReadSetting(user.FullName, key: "Workspace/Main Window State"));
            _ = Start(user.FullName, play: (_, _) => AssertNotMinimized());
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public unsafe void ClosedFullscreenAfterMaximizedKeepsMaximized()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(ClosedFullscreenAfterMaximizedKeepsMaximized), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-full-maximized-");
        try
        {
            Seed(user.FullName, displayMode: 0);
            _ = Start(user.FullName, play: (form, host) =>
            {
                Assert.True(SDL_MaximizeWindow(SdlWindow()), userMessage: SDL_GetError());
                AssertMaximized();
                form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
                Assert.Equal(WindowState.Maximized, host.Display.CurrentWindowState);
            });
            Assert.Equal(2, ReadSetting(user.FullName, key: "Workspace/Main Window State"));
            _ = Start(user.FullName, play: (form, host) =>
            {
                Assert.Equal(WindowState.Maximized, host.Display.CurrentWindowState);
                form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
                form.Run((int)form.Display.PresentedFrames + 3);
                Assert.False(host.Display.Fullscreen);
                Assert.Equal(WindowState.Maximized, host.Display.CurrentWindowState);
                AssertMaximized();
            });
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void DamagedWindowPositionsFallBackToMinimum()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(DamagedWindowPositionsFallBackToMinimum), output: null))
        {
            return;
        }

        foreach ((string name, string text) in new[]
        {
            ("outside-int", "2147483648,0,800,600"),
            ("overflow", "-2147483648,0,2147483647,600"),
            ("fewer", "0,0,800"),
            ("text", "not-a-size"),
            ("negative-overflow", "2147483647,0,-2147483648,600"),
        })
        {
            RestartCase(name: $"damaged-{name}", seed: directory =>
            {
                Seed(directory, displayMode: 0, scale: 1);
                WriteRawPosition(directory, value: text);
            }, expected: (640, 480));
        }
    }

    private static int StartMobile(string directory)
    {
        using SdlHost host = new(InstalledSave.Root, userDirectory: directory, scale: 1, fullscreen: false, hidden: true, dialogs: new QuietDialogs(), vsync: false,
            minimumImage: (640, 320), fullscreenCapability: FullscreenCapability.Hidden);
        RtlHost.InstallHost(host);
        using MainForm form = MainForm.Create(host.Display);
        return host.Display.RequestedScale;
    }

    private static unsafe void AssertNotMinimized()
        => Assert.True((SDL_GetWindowFlags(SdlWindow()) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) == 0);

    private static (int Width, int Height) Start(string directory, int scale = 1, bool scaleForced = false, bool? fullscreen = null, Action<MainForm, SdlHost>? play = null)
    {
        using SdlHost host = new(InstalledSave.Root, userDirectory: directory, scale, fullscreen: fullscreen, hidden: true, dialogs: new QuietDialogs(), vsync: false, displayModeForced: scaleForced, scaleForced: scaleForced);
        RtlHost.InstallHost(host);
        using MainForm form = MainForm.Create(host.Display);
        form.Run((int)form.Display.PresentedFrames + 3);
        play?.Invoke(form, host);
        return WindowPixelSize();
    }

    private static unsafe void AssertMaximized()
        => Assert.True((SDL_GetWindowFlags(SdlWindow()) & SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) != 0);

    private static unsafe void ResizeOutput(MainForm form, SdlHost host, int width, int height)
    {
        Assert.True(SDL_SetWindowSize(SdlWindow(), w: ToPoints(width), h: ToPoints(height)), userMessage: SDL_GetError());
        for (int i = 0; i < 3; i++)
        {
            host.Display.PumpEvents(form);
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private static (int Width, int Height) FittedMinimumWindowSize(int requested)
    {
        (int usableWidth, int usableHeight) = UsableOutputSize();
        int scale = VideoScale.Fit(requested, usableWidth, usableHeight, minimumWidth: 640, minimumHeight: 480);
        return (640 * scale, 480 * scale);
    }

    private static unsafe (int Width, int Height) UsableOutputSize()
    {
        SDL_Rect usable;
        Assert.True(SDL_GetDisplayUsableBounds(SDL_GetDisplayForWindow(SdlWindow()), rect: &usable), userMessage: SDL_GetError());
        int top, left, bottom, right;
        if (!SDL_GetWindowBordersSize(SdlWindow(), top: &top, left: &left, bottom: &bottom, right: &right))
        {
            (top, left, bottom, right) = (SdlDisplayHost.FrameAllowanceTop, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge, SdlDisplayHost.FrameAllowanceEdge);
        }

        float density = SDL_GetWindowPixelDensity(SdlWindow());
        return ((int)((usable.w - left - right) * density), (int)((usable.h - top - bottom) * density));
    }

    private static unsafe (int Width, int Height) WindowPixelSize()
    {
        int width, height;
        Assert.True(SDL_GetWindowSizeInPixels(SdlWindow(), w: &width, h: &height), userMessage: SDL_GetError());
        return (width, height);
    }

    private static unsafe int ToPoints(int pixels) => (int)Math.Ceiling(pixels / SDL_GetWindowPixelDensity(SdlWindow()));

    private static void WritePosition(string directory, string value)
        => new JsonSettingsStore(directory).Write(@"\Software\Triumph Studios\Age of Wonders\Workspace\Main Window Position", value: value);

    private static void WriteRawPosition(string directory, string value)
    {
        string json = $$"""
        {
          "General/Skip Intro": { "kind": "boolean", "value": true },
          "Video/Display Mode": { "kind": "integer", "value": 0 },
          "Workspace/Main Window Position": { "kind": "string", "value": {{JsonSerializer.Serialize(value)}} }
        }
        """;
        File.WriteAllText(Path.Combine(directory, "settings.json"), contents: json);
    }
}

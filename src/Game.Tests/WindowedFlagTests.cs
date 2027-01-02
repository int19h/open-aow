using System.Diagnostics;
using System.Text.RegularExpressions;
using Aow.Game.Host;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using SDL;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 537. --windowed is the mirror of --fullscreen. Both together are refused. A mode
/// forced from the command line is not written back, and neither is the size, unless the player
/// chooses a mode with Alt+Enter or Apply in the video options.
/// </summary>
public sealed class WindowedFlagTests
{
    [Fact]
    public void WindowedRequestsAWindowAndFullscreenRequestsFullScreen()
    {
        Assert.False(DisplayModeRequest.Read(["--windowed"]).Fullscreen);
        Assert.False(DisplayModeRequest.Read(["--windowed"]).Conflict);
        Assert.True(DisplayModeRequest.Read(["--fullscreen"]).Fullscreen);
        Assert.False(DisplayModeRequest.Read(["--fullscreen"]).Conflict);
        Assert.Null(DisplayModeRequest.Read(["--scale", "2"]).Fullscreen);
        Assert.False(DisplayModeRequest.Read([]).Conflict);
    }

    [Fact]
    public async Task HelpListsWindowed()
    {
        (int code, string output, string error) = await Launch("--help");
        Assert.Equal(0, code);
        Assert.Contains("--windowed", output, comparisonType: StringComparison.Ordinal);
        Assert.Contains("--fullscreen", output, comparisonType: StringComparison.Ordinal);
        Assert.Contains("Passing --fullscreen and --windowed together is refused.", output, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("Title scene", output + error, comparisonType: StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--fullscreen", "--windowed")]
    [InlineData("--windowed", "--fullscreen")]
    public async Task BothFlagsAreRefused(string first, string second)
    {
        (int code, string output, string error) = await Launch(first, second);
        string text = output + error;
        Assert.Equal(1, code);
        Assert.Contains("--windowed", text, comparisonType: StringComparison.Ordinal);
        Assert.Contains("--fullscreen", text, comparisonType: StringComparison.Ordinal);
        Assert.Contains("[--fullscreen] [--windowed]", error, comparisonType: StringComparison.Ordinal);
        Assert.Contains("Passing --fullscreen and --windowed together is refused.", error, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("Title scene", text, comparisonType: StringComparison.Ordinal);
    }

    internal static async Task<(int Code, string Output, string Error)> Launch(params string[] arguments)
    {
        string game = GameAssembly();
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-537-cli-");
        try
        {
            ProcessStartInfo start = new("dotnet")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(game)!,
            };
            start.ArgumentList.Add(game);
            foreach (string argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            start.ArgumentList.Add("--user-data");
            start.ArgumentList.Add(user.FullName);
            _ = start.Environment.Remove("AOW_GAME_ROOT");
            start.Environment["SDL_VIDEODRIVER"] = "dummy";
            start.Environment["SDL_AUDIODRIVER"] = "dummy";
            using Process process = Process.Start(start)!;
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            return (process.ExitCode, await output, await error);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    // The built game, next to its runtime config. The test output copies the assembly without that file.
    internal static string GameAssembly()
    {
        DirectoryInfo configuration = new(AppContext.BaseDirectory);
        DirectoryInfo? bin = configuration.Parent?.Parent;
        string game = bin is null ? "" : Path.Combine(bin.FullName, "Aow", configuration.Name, "OpenAoW.dll");
        Assert.True(File.Exists(game), userMessage: game);
        return game;
    }
}

/// <summary>
/// The hidden SDL window. A run is MainForm over that window, the same host the tests already use.
/// Startup changes process-wide state, so the runs go in a fresh test process. That process starts
/// the SDL window-test host, and the host's main thread does the window work.
/// </summary>
[Collection("SDL window")]
public sealed partial class WindowedFlagRunTests
{
    [InstalledSdlWindowFact]
    public void ASavedFullScreenModeStartsWindowed()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(ASavedFullScreenModeStartsWindowed), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-537-start-");
        try
        {
            Seed(user.FullName, displayMode: 1);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, dialogs: new QuietDialogs(), vsync: false))
            {
                Assert.False(host.Display.Fullscreen);
            }

            Assert.Equal(1, ReadDisplayMode(user.FullName));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void LegacyDisplaySizeMigratesAtStartup()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(LegacyDisplaySizeMigratesAtStartup), output: null))
        {
            return;
        }

        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-legacy-");
        try
        {
            Seed(user.FullName, displayMode: 1, width: 1_920, height: 1_080);
            using SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: null, hidden: true, dialogs: new QuietDialogs(), vsync: false);
            (int desktopWidth, int desktopHeight) = host.Display.DesktopSize;
            int expected = VideoScale.FromLegacySize(1_920, 1_080, desktopWidth, desktopHeight, 640, 480, fullscreen: true).Scale;
            Assert.Equal(expected, host.Display.Scale);
            Assert.True(host.Display.Fullscreen);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledSdlWindowFact]
    public void LegacyWindowedSizesKeepTheirWindowAndScaleOne()
    {
        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: nameof(LegacyWindowedSizesKeepTheirWindowAndScaleOne), output: null))
        {
            return;
        }

        LegacyWindow(800, 600, expectedWidth: 800, expectedHeight: 600);
        LegacyWindow(500, 400, expectedWidth: 640, expectedHeight: 480);
        LegacyWindow(1_920, null, expectedWidth: 640, expectedHeight: 480);
        LegacyWindow(null, 600, expectedWidth: 640, expectedHeight: 480);
        LegacyWindow(1_920, 0, expectedWidth: 640, expectedHeight: 480);
        LegacyWindow(800, 600, expectedWidth: 800, expectedHeight: 600, damagedScale: true);
    }

    private static unsafe void LegacyWindow(int? width, int? height, int expectedWidth, int expectedHeight, bool damagedScale = false)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-815-window-legacy-");
        try
        {
            Seed(user.FullName, displayMode: 0, width: width, height: height);
            if (damagedScale)
            {
                new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\Video\Scale", value: "damaged");
            }

            using SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: null, hidden: true, dialogs: new QuietDialogs(), vsync: false);
            Assert.False(host.Display.Fullscreen);
            Assert.Equal(1, host.Display.RequestedScale);
            // X11 answers a new size only after the window system has applied it.
            _ = SDL_SyncWindow(SdlWindow());
            Assert.Equal((expectedWidth, expectedHeight), host.Display.ClientSize);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledManifestWindowFact]
    public async Task AForcedModeStaysUnlessThePlayerSwitches()
        => await Isolate(nameof(AForcedModeStaysUnlessThePlayerSwitches), () =>
        {
            RunCase(savedMode: 1, fullscreen: false, play: null, expectedMode: 1);
            RunCase(savedMode: 0, fullscreen: true, play: null, expectedMode: 0);
            RunCase(savedMode: 1, fullscreen: true, play: SwitchWithAltEnter, expectedMode: 0);
            RunCase(savedMode: 0, fullscreen: false, play: SwitchWithTheVideoDialog, expectedMode: 1);
        });

    [InstalledManifestWindowFact]
    public async Task AForcedScaleStaysUnlessThePlayerApplies()
    {
        int expectedStored = 0;
        await Isolate(nameof(AForcedScaleStaysUnlessThePlayerApplies), () =>
        {
            RunFold(name: "forced-scale", fullscreen: false, savedMode: 0, width: null, height: null, play: null,
                check: directory => Assert.Equal(3, Assert.IsType<int>(ReadSetting(directory, key: "Video/Scale"))),
                displayModeForced: true, scale: 2, scaleForced: true, savedScale: 3);
            RunFold(name: "chosen-scale", fullscreen: false, savedMode: 0, width: null, height: null,
                play: (form, host) =>
                {
                    VideoDialog video = form.UI.VideoDialog;
                    video.ShowModes();
                    bool picked = video.DisplayModesList.Selected != 0;
                    expectedStored = picked ? 1 : 3;
                    video.DisplayModesList.Selected = 0;
                    video.ApplyBtnClick();
                    Assert.Equal(picked ? 1 : 2, host.Display.RequestedScale);
                },
                check: directory => Assert.Equal(expectedStored, Assert.IsType<int>(ReadSetting(directory, key: "Video/Scale"))),
                displayModeForced: true, scale: 2, scaleForced: true, savedScale: 3);
        });
    }

    [InstalledManifestWindowFact]
    public async Task AnUnforcedRunWithoutAScaleChoiceStoresNoScale()
        => await Isolate(nameof(AnUnforcedRunWithoutAScaleChoiceStoresNoScale), () => RunFold(
            name: "unforced",
            fullscreen: null,
            savedMode: 0,
            width: null,
            height: null,
            play: (_, host) => Assert.False(host.Display.Fullscreen),
            check: directory =>
            {
                Assert.Equal(0, ReadDisplayMode(directory));
                Assert.Null(ReadSetting(directory, key: "Video/Scale"));
                Assert.Null(ReadSetting(directory, key: "Video/Large Title Screen"));
            }));

    [InstalledManifestWindowFact]
    public async Task UntouchedApplyDoesNotPersistForcedValues()
        => await Isolate(nameof(UntouchedApplyDoesNotPersistForcedValues), () => RunFold(
            name: "untouched-apply",
            fullscreen: false,
            displayModeForced: true,
            scale: 2,
            scaleForced: true,
            savedScale: 3,
            savedMode: 1,
            width: 1_024,
            height: 768,
            play: (form, host) =>
            {
                VideoDialog video = form.UI.VideoDialog;
                video.ShowModes();
                Assert.Equal(host.Display.Scale - 1, video.CurrentMode());
                Assert.Equal(host.Display.Scale - 1, video.DisplayModesList.Selected);
                video.ApplyBtnClick();
                form.Run((int)form.Display.PresentedFrames + 2);
                Assert.False(host.Display.Fullscreen);
            },
            check: directory =>
            {
                Assert.Equal(1, ReadDisplayMode(directory));
                Assert.Equal(3, ReadSetting(directory, key: "Video/Scale"));
            }));

    [InstalledManifestWindowFact]
    public async Task ApplyOfAFullScreenScaleDoesNotSaveAnUnchangedMode()
    {
        int applied = 0;
        await Isolate(nameof(ApplyOfAFullScreenScaleDoesNotSaveAnUnchangedMode), () => RunFold(
            name: "apply-size",
            fullscreen: true,
            displayModeForced: true,
            savedMode: 0,
            width: 640,
            height: 480,
            play: (form, host) => applied = ApplyFullScreenScale(form, host),
            check: directory =>
            {
                Assert.Equal(0, ReadDisplayMode(directory));
                Assert.Equal(applied, Assert.IsType<int>(ReadSetting(directory, key: "Video/Scale")));
            }));
    }

    [InstalledManifestWindowFact]
    public async Task ASwapNotChosenByThePlayerDoesNotMark()
        => await Isolate(nameof(ASwapNotChosenByThePlayerDoesNotMark), () => RunFold(
            name: "unmarked-swap",
            fullscreen: true,
            displayModeForced: true,
            savedMode: 1,
            width: null,
            height: null,
            play: (form, host) =>
            {
                Assert.True(host.Display.Fullscreen);
                _ = form.Display.SwapDisplayController();
                Assert.False(host.Display.Fullscreen);
            },
            check: directory =>
            {
                Assert.Equal(1, ReadDisplayMode(directory));
                object? storedWidth = ReadSetting(directory, key: "Video/Display Width");
                Assert.True(storedWidth is null, userMessage: $"Display Width {storedWidth}");
                object? storedHeight = ReadSetting(directory, key: "Video/Display Height");
                Assert.True(storedHeight is null, userMessage: $"Display Height {storedHeight}");
            }));

    [InstalledManifestWindowFact]
    public async Task AMessageBoxInAForcedFullScreenRunLeavesTheSavedMode()
    {
        SdlDisplayHost.MessageBoxResultForTests = 1;
        try
        {
            await Isolate(nameof(AMessageBoxInAForcedFullScreenRunLeavesTheSavedMode), () => RunFold(
                name: "message-box",
                fullscreen: true,
                displayModeForced: true,
                savedMode: 0,
                width: null,
                height: null,
                play: (_, host) =>
                {
                    Assert.True(host.Display.Fullscreen);
                    int openings = 0;
                    host.Display.MessageBoxOpening = () =>
                    {
                        openings++;
                        Assert.True(host.Display.Fullscreen);
                    };
                    int pressed = host.Display.ShowMessageBox(new DialogRequest("Saved", Caption: "Age of Wonders", Flags: 0, DefaultResult: 1));
                    Assert.Equal(1, pressed);
                    Assert.Equal(1, openings);
                    Assert.True(host.Display.Fullscreen);
                },
                check: directory =>
                {
                    Assert.Equal(0, ReadDisplayMode(directory));
                    object? storedWidth = ReadSetting(directory, key: "Video/Display Width");
                    object? storedHeight = ReadSetting(directory, key: "Video/Display Height");
                    Assert.True(storedWidth is null, userMessage: $"Display Width {storedWidth}");
                    Assert.True(storedHeight is null, userMessage: $"Display Height {storedHeight}");
                }));
        }
        finally
        {
            SdlDisplayHost.MessageBoxResultForTests = null;
        }
    }

    private static void RunCase(int savedMode, bool fullscreen, Action<MainForm, SdlHost>? play, int expectedMode)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-537-run-");
        QuietDialogs dialogs = new();
        try
        {
            Seed(user.FullName, displayMode: savedMode);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: fullscreen, hidden: true, dialogs: dialogs, vsync: false, displayModeForced: true))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display);
                form.Run((int)form.Display.PresentedFrames + 3);
                Assert.Equal(fullscreen, actual: host.Display.Fullscreen);
                play?.Invoke(form, host);
                Assert.Empty(dialogs.Texts);
            }

            Assert.Equal(expectedMode, ReadDisplayMode(user.FullName));
            if (play is null)
            {
                object? storedWidth = ReadSetting(user.FullName, key: "Video/Display Width");
                object? storedHeight = ReadSetting(user.FullName, key: "Video/Display Height");
                Assert.True(storedWidth is null, userMessage: $"Display Width {storedWidth}");
                Assert.True(storedHeight is null, userMessage: $"Display Height {storedHeight}");
            }
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static async Task Isolate(string testName, Action body)
    {
        const string variable = "AOW_WINDOWED_FLAG_ISOLATED";
        if (Environment.GetEnvironmentVariable(variable) != testName)
        {
            ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("vstest");
            start.ArgumentList.Add(typeof(WindowedFlagRunTests).Assembly.Location);
            start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(WindowedFlagRunTests)}.{testName}");
            start.ArgumentList.Add("/logger:console;verbosity=detailed");
            start.Environment[variable] = testName;
            using Process process = Process.Start(start)!;
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> error = process.StandardError.ReadToEndAsync();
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

            string log = await output + await error;
            Assert.True(process.ExitCode == 0 && Regex.IsMatch(log, pattern: @"Total tests: 1\s+Passed: 1\s"), userMessage: log);
            return;
        }

        if (SdlWindowTestHost.Dispatch(typeof(WindowedFlagRunTests), methodName: testName, output: null))
        {
            return;
        }

        InstalledGameGuard guard = new(InstalledSave.Root);
        body();
        guard.Verify();
    }

    private static void RunFold(string name, bool? fullscreen, int savedMode, int? width, int? height, Action<MainForm, SdlHost>? play, Action<string> check, bool displayModeForced = false, int scale = 1, bool scaleForced = false, int? savedScale = null)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory($"openaow-537-{name}-");
        QuietDialogs dialogs = new();
        try
        {
            Seed(user.FullName, displayMode: savedMode, width: width, height: height, scale: savedScale);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: scale, fullscreen: fullscreen, hidden: true, dialogs: dialogs, vsync: false, displayModeForced: displayModeForced, scaleForced: scaleForced))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display);
                form.Run((int)form.Display.PresentedFrames + 3);
                play?.Invoke(form, host);
                Assert.Empty(dialogs.Texts);
            }

            check(user.FullName);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static int ApplyFullScreenScale(MainForm form, SdlHost host)
    {
        VideoDialog video = form.UI.VideoDialog;
        video.ShowModes();
        int current = host.Display.Scale - 1;
        int selected = video.DisplayModesList.Items.Count > 1 && current == 0 ? 1 : 0;
        int expectedRequest = selected == current ? host.Display.RequestedScale : selected + 1;
        video.DisplayModesList.Selected = selected;
        video.ApplyBtnClick();
        form.Run((int)form.Display.PresentedFrames + 2);
        Assert.True(host.Display.Fullscreen);
        Assert.Equal(selected + 1, host.Display.Scale);
        Assert.Equal(expectedRequest, host.Display.RequestedScale);
        return host.Display.RequestedScale;
    }

    private static void SwitchWithAltEnter(MainForm form, SdlHost host)
    {
        bool before = host.Display.Fullscreen;
        PushAltReturn();
        form.Run((int)form.Display.PresentedFrames + 2);
        Assert.NotEqual(before, actual: host.Display.Fullscreen);
    }

    private static void SwitchWithTheVideoDialog(MainForm form, SdlHost host)
    {
        Assert.False(host.Display.Fullscreen);
        VideoDialog video = form.UI.VideoDialog;
        video.ShowModes();
        Assert.True(video.DisplayModesList.Items.Count > 0);
        video.FullscreenCheckBox.Checked = true;
        video.FullscreenCBChange(video.FullscreenCheckBox);
        video.ApplyBtnClick();
        form.Run((int)form.Display.PresentedFrames + 2);
        Assert.True(host.Display.Fullscreen);
    }

    private static void Seed(string directory, int displayMode, int? width = null, int? height = null, int? scale = null)
    {
        JsonSettingsStore store = new(directory);
        store.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Mode", value: displayMode);
        if (scale is int storedScale)
        {
            store.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Scale", value: storedScale);
        }
        if (width is int seededWidth)
        {
            store.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Width", value: seededWidth);
        }

        if (height is int seededHeight)
        {
            store.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Height", value: seededHeight);
        }

        store.Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
    }

    private static int ReadDisplayMode(string directory)
        => Assert.IsType<int>(ReadSetting(directory, key: "Video/Display Mode"));

    private static object? ReadSetting(string directory, string key)
        => new JsonSettingsStore(directory).Read(key);

    private sealed class QuietDialogs : IDialogService
    {
        public List<string> Texts { get; } = [];

        public int Show(DialogRequest request)
        {
            Texts.Add(request.Text);
            return request.DefaultResult;
        }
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
}

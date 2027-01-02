using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Microsoft.Extensions.Logging;
using SDL;
using Xunit.Abstractions;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 756. A phone ends the game in the background without Dispose, so the way to the background
/// writes the settings that Dispose writes. The tests push the event that a phone sends into a hidden
/// window on the desktop and never pump it, because a phone can stop the process before the next pump.
/// </summary>
[Collection("SDL window")]
public sealed class SuspendSettingsTests(ITestOutputHelper output)
{
    private const string CaseVariable = "AOW_SUSPEND756_CASE";

    [InstalledManifestWindowFact]
    public Task TheWayToTheBackgroundWritesWhatDisposeWrites() => RunAlone(PlaySuspend);

    [SdlWindowFact]
    public void AnExceptionOnTheWayToTheBackgroundGoesToTheLog()
    {
        if (SdlWindowTestHost.Dispatch(typeof(SuspendSettingsTests), methodName: nameof(AnExceptionOnTheWayToTheBackgroundGoesToTheLog), output: output))
        {
            return;
        }

        RememberingLogger logger = new();
        using IDisposable logs = RtlHost.IsolateLoggerFactory(new RememberingFactory(logger));
        using SdlDisplayHost host = new("OpenAoW test", hidden: true) { Suspending = static () => throw new IOException("disk full") };
        Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
        _ = Assert.Single(logger.Errors, error => error is IOException { Message: "disk full" });
    }

    [SdlWindowFact]
    public void OnlyTheBackgroundAndTheEndOnTheWindowThreadSave()
    {
        if (SdlWindowTestHost.Dispatch(typeof(SuspendSettingsTests), methodName: nameof(OnlyTheBackgroundAndTheEndOnTheWindowThreadSave), output: output))
        {
            return;
        }

        RememberingLogger logger = new();
        using IDisposable logs = RtlHost.IsolateLoggerFactory(new RememberingFactory(logger));
        int saves = 0;
        using (SdlDisplayHost host = new("OpenAoW test", hidden: true) { Suspending = () => saves++ })
        {
            Send(SDL_EventType.SDL_EVENT_WILL_ENTER_BACKGROUND);
            Send(SDL_EventType.SDL_EVENT_DID_ENTER_FOREGROUND);
            Send(SDL_EventType.SDL_EVENT_LOW_MEMORY);
            Assert.Equal(0, saves);
            Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
            Assert.Equal(1, saves);
            Send(SDL_EventType.SDL_EVENT_TERMINATING);
            Assert.Equal(2, saves);
            Assert.DoesNotContain(logger.Warnings, text => text.Contains("settings", comparisonType: StringComparison.Ordinal));

            Thread other = new(() => Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND));
            other.Start();
            other.Join();
            Assert.Equal(2, saves);
            string warning = Assert.Single(logger.Warnings, text => text.Contains("settings", comparisonType: StringComparison.Ordinal));
            Assert.Equal("SDL: the settings were not saved, because SDL_EVENT_DID_ENTER_BACKGROUND came from a thread other than the window thread.", warning);
        }

        // The host has left SDL, and a second host gets the events of its own.
        using SdlDisplayHost second = new("OpenAoW test", hidden: true);
        Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
        Assert.Equal(2, saves);
    }

    private static void PlaySuspend(ITestOutputHelper output)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-756-");
        string file = Path.Combine(user.FullName, "settings.json");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            byte[] suspended;
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false);
                form.Run((int)form.Display.PresentedFrames + 3);
                int music = form.UI.SoundDialog.MusicVolumeSlider.Position == 7 ? 8 : 7;
                form.UI.SoundDialog.MusicVolumeSlider.Position = music;
                form.UI.SoundDialog.EffectsVolumeSlider.Position = music + 1;
                form.UI.SoundDialog.SoundQuality = 2;
                form.UI.MultiWindow.TcpNameEdit.Text = "Lundar";
                Window realm = form.UI.RealmWindow.Window;
                realm.WinLeft = 31;
                realm.WinTop = 47;

                // The window tells in this way that the player moved it.
                realm.RaiseChange();
                realm.RaisePlacedByPlayer();

                long start = Stopwatch.GetTimestamp();
                Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
                output.WriteLine($"The save on the way to the background took {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F1} ms.");
                suspended = File.ReadAllBytes(file);
                JsonSettingsStore stored = new(user.FullName);
                Assert.Equal(music, stored.Read("Sound/Music Volume"));
                Assert.Equal(music + 1, stored.Read("Sound/SFX Volume"));
                Assert.Equal(2, stored.Read("Sound/Sound Quality"));
                Assert.Equal("Lundar", stored.Read("General/strings/0"));
                Assert.StartsWith("31,47,", Assert.IsType<string>(stored.Read("General/rectangles/5")), comparisonType: StringComparison.Ordinal);

                // iOS reports the way to the background twice.
                Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
                Assert.Equal(suspended, File.ReadAllBytes(file));
            }

            // The exit has nothing to add, so the background event left out nothing that Dispose writes.
            Assert.Equal(suspended, File.ReadAllBytes(file));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    // SDL calls the watches inside this call, on the calling thread. That is the way of the event on a phone.
    private static unsafe void Send(SDL_EventType type)
    {
        SDL_Event sent = new() { type = (uint)type };
        Assert.True(SDL_PushEvent(&sent), userMessage: SDL_GetError());
    }

    // The start of the game changes the whole process, so the run gets a process of its own. That
    // process starts the window-test host, whose main thread does the window work.
    private async Task RunAlone(Action<ITestOutputHelper> play, [CallerMemberName] string name = "")
    {
        if (Environment.GetEnvironmentVariable(CaseVariable) == name)
        {
            if (!SdlWindowTestHost.Dispatch(typeof(SuspendSettingsTests), methodName: name, output: output))
            {
                InstalledGameGuard guard = new(InstalledSave.Root);
                play(output);
                guard.Verify();
            }

            return;
        }

        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(SuspendSettingsTests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(SuspendSettingsTests)}.{name}");
        start.ArgumentList.Add("/logger:console;verbosity=detailed");
        start.Environment[CaseVariable] = name;
        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        // The window-test host allows 300 seconds.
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

        string log = await stdout + await stderr;
        output.WriteLine(log);
        Assert.True(process.ExitCode == 0 && Regex.IsMatch(log, pattern: @"Total tests: 1\s+Passed: 1\s"), userMessage: log);
    }

    private sealed class RememberingLogger : ILogger
    {
        public List<Exception> Errors { get; } = [];
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error && exception is not null)
            {
                Errors.Add(exception);
            }
            else if (logLevel == LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }

    private sealed class RememberingFactory(RememberingLogger logger) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => logger;

        public void AddProvider(ILoggerProvider provider) { }

        public void Dispose() { }
    }
}

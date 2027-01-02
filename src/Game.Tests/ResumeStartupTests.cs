using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Aow.Formats;
using Aow.Game.Host;
using Aow.Game.Magic.Spells;
using Aow.Game.Saves;
using Aow.Platform;
using SDL;
using Xunit.Abstractions;
using static SDL.SDL3;

namespace Aow.Game.Tests;

[Collection("SDL window")]
public sealed class ResumeStartupTests(ITestOutputHelper output)
{
    private const string CaseVariable = "AOW_RESUME817_CASE";

    [InstalledManifestWindowFact]
    public Task TheNextStartContinuesAndTheNextBackgroundWritesOnce() => RunAlone(Play);

    private static void Play(ITestOutputHelper output)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-817-start-");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            string realName;
            int day;
            string source = TestData.RequireSave("autosave.asg");
            string staged = Path.Combine(user.FullName, "Save", "largest.oasg");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
            File.Copy(source, destFileName: staged, overwrite: true);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display, argument: staged, mute: true, audioOutput: false);
                Run(form, count: 12);
                form.UI.Engine.Hooks.SuppressAI = true;
                form.UI.NewTurnDialog.Window.Visible = false;
                Run(form, count: 4);
                ResumeSaveInfo written = default!;
                for (int i = 0; i < 3; i++)
                {
                    long started = Stopwatch.GetTimestamp();
                    written = ResumeSave.WriteSnapshot(form.UI.Engine);
                    Console.WriteLine($"Open resume write {i + 1}: {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1} ms");
                }
                realName = form.UI.Engine.StrategicMap.FileName;
                day = form.UI.Engine.StrategicMap.Day;
                Assert.True(File.Exists(written.Path));
                byte[] open = File.ReadAllBytes(written.Path);
                Console.WriteLine($"Open resume size: {open.Length} bytes, source: {new FileInfo(source).Length} bytes");
                for (int i = 0; i < 3; i++)
                {
                    long started = Stopwatch.GetTimestamp();
                    byte[] packed = PackedDocument.Pack(open);
                    Console.WriteLine($"Zstandard packing {i + 1}: {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1} ms, {packed.Length} bytes");
                }
            }
            string resumePath = Path.Combine(user.FullName, "Save", ResumeSave.FileName);
            byte[] interrupted = File.ReadAllBytes(resumePath);
            using (SdlHost refusedHost = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(refusedHost);
                using MainForm refused = MainForm.Create(refusedHost.Display, mute: true, audioOutput: false, allowsResume: true);
                Assert.True(refused.UI.ConfirmationDialog.Window.Visible);
                refused.UI.ConfirmationDialog.DButtonClick();
                Assert.Equal(DeferredSetupAction.None, GameHost.DeferredSetupAction);
                Assert.True(File.Exists(resumePath));
            }

            File.WriteAllBytes(resumePath, bytes: interrupted);
            string autosavePath = Path.Combine(user.FullName, "Save", "autosave.oasg");
            File.WriteAllBytes(autosavePath, bytes: interrupted);
            File.SetLastWriteTimeUtc(autosavePath, lastWriteTimeUtc: DateTime.UtcNow.AddSeconds(2));

            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
                Assert.True(form.UI.ConfirmationDialog.Window.Visible);
                Assert.Contains(Path.GetFileName(realName), form.UI.ConfirmationDialog.MessageLabel.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
                Assert.Contains(day.ToString(), form.UI.ConfirmationDialog.MessageLabel.Text, comparisonType: StringComparison.Ordinal);

                form.UI.ConfirmationDialog.yesBtnClick();
                Assert.EndsWith("autosave.oasg", form.UI.FileDialogWindow.LastFileName, comparisonType: StringComparison.OrdinalIgnoreCase);
                Run(form, count: 8);
                form.UI.Engine.Hooks.SuppressAI = true;
                form.UI.NewTurnDialog.Window.Visible = false;
                Run(form, count: 4);
                Assert.Equal(realName, form.UI.Engine.StrategicMap.FileName);
                string resume = Path.Combine(user.FullName, "Save", ResumeSave.FileName);

                Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
                Assert.True(File.Exists(resume));
                byte[] first = File.ReadAllBytes(resume);
                Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
                Assert.Equal(first, File.ReadAllBytes(resume));
            }
            Assert.False(File.Exists(Path.Combine(user.FullName, "Save", ResumeSave.FileName)));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledManifestWindowFact]
    public Task SystemEndKeepsTheResumeForTheNextStart() => RunAlone(PlaySystemEnd);

    private static void PlaySystemEnd(ITestOutputHelper output)
    {
        RunSystemEndCase(useWindowsMessages: false);
        if (OperatingSystem.IsWindows())
        {
            RunSystemEndCase(useWindowsMessages: true);
        }
    }

    private static void RunSystemEndCase(bool useWindowsMessages)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-817-end-");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            string staged = InstalledSave.Stage(user.FullName);
            SessionEndSource.ManualSource manual = new();
            Func<nint, Action, Action, ISessionEndSource> previous = SessionEndSource.FactoryForTests;
            if (!useWindowsMessages)
            {
                SessionEndSource.FactoryForTests = (_, _, _) => manual;
            }
            string resume = Path.Combine(user.FullName, "Save", ResumeSave.FileName);
            try
            {
                using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
                {
                    RtlHost.InstallHost(host);
                    MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
                    form.UI.FileDialogWindow.LastFileName = staged;
                    GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
                    Run(form, count: 12);
                    form.UI.Engine.Hooks.SuppressAI = true;
                    form.UI.NewTurnDialog.Window.Visible = false;
                    Run(form, count: 4);
                    Assert.True(ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false));
                    if (useWindowsMessages)
                    {
                        nint window = WindowHandle();
                        _ = SdlWindowTestHost.SendSessionMessage(window, message: 0x0011, wParam: 0);
                        Assert.False(form.IsClosed);
                        _ = SdlWindowTestHost.SendSessionMessage(window, message: 0x0016, wParam: 1);
                    }
                    else
                    {
                        manual.End();
                        Send(SDL_EventType.SDL_EVENT_QUIT);
                    }
                    Run(form, count: 1);
                    form.Dispose();
                    Assert.True(File.Exists(resume));
                }

                using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
                {
                    RtlHost.InstallHost(host);
                    using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
                    Assert.True(form.UI.ConfirmationDialog.Window.Visible);
                }
            }
            finally
            {
                SessionEndSource.FactoryForTests = previous;
            }
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledManifestWindowFact]
    public Task AChangedGameIsWrittenAgainEvenWhenTheOldFingerprintMatches() => RunAlone(PlayChangedGame);

    private static void PlayChangedGame(ITestOutputHelper output)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-817-change-");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            string staged = InstalledSave.Stage(user.FullName);
            using SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false);
            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
            form.UI.FileDialogWindow.LastFileName = staged;
            GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
            Run(form, count: 12);
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 4);
            string resume = Path.Combine(user.FullName, "Save", ResumeSave.FileName);
            Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
            byte[] first = File.ReadAllBytes(resume);
            form.UI.Engine.StrategicMap.Players[form.UI.Engine.StrategicMap.SeatedPlayer].MagicControl.ResearchSpellId = SpellId.Flood;
            Send(SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND);
            Assert.NotEqual(first, File.ReadAllBytes(resume));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    [InstalledManifestWindowFact]
    public Task AMissingRealSaveKeepsItsResumeAndAnUnsupportedVersionIsOnlyARefusal() => RunAlone(PlayRefusals);

    private static void PlayRefusals(ITestOutputHelper output)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-817-refusal-");
        try
        {
            new JsonSettingsStore(user.FullName).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            string staged = InstalledSave.Stage(user.FullName);
            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(host);
                using MainForm form = MainForm.Create(host.Display, argument: staged, mute: true, audioOutput: false);
                Run(form, count: 12);
                form.UI.Engine.Hooks.SuppressAI = true;
                form.UI.NewTurnDialog.Window.Visible = false;
                Run(form, count: 4);
                ResumeSaveInfo written = ResumeSave.WriteSnapshot(form.UI.Engine);
                File.Delete(staged);
                ResumeSave.Reconcile(form.UI.Engine);
                Assert.True(File.Exists(written.Path));
                string text = File.ReadAllText(written.Path);
                File.WriteAllText(written.Path, contents: text.Replace("\"$version\": 18", "\"$version\": 19", comparisonType: StringComparison.Ordinal));
            }

            using (SdlHost host = new(InstalledSave.Root, userDirectory: user.FullName, scale: 1, fullscreen: false, hidden: true, vsync: false))
            {
                RtlHost.InstallHost(host);
                string? message = null;
                LegacyApplication.MessageHandler = text => message = text;
                using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
                Assert.False(form.UI.ConfirmationDialog.Window.Visible);
                Assert.True(form.UI.TitleScene.Window.Visible);
                Assert.Contains("cannot be continued", message, comparisonType: StringComparison.Ordinal);
            }
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static unsafe nint WindowHandle()
    {
        int count;
        SDL_Window** windows = SDL_GetWindows(&count);
        try
        {
            Assert.Equal(1, count);
            return SDL_GetPointerProperty(SDL_GetWindowProperties(windows[0]), name: SDL_PROP_WINDOW_WIN32_HWND_POINTER, default_value: 0);
        }
        finally
        {
            SDL_free(windows);
        }
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private static unsafe void Send(SDL_EventType type)
    {
        SDL_Event sent = new() { type = (uint)type };
        Assert.True(SDL_PushEvent(&sent), userMessage: SDL_GetError());
    }

    private async Task RunAlone(Action<ITestOutputHelper> play, [CallerMemberName] string name = "")
    {
        if (Environment.GetEnvironmentVariable(CaseVariable) == name)
        {
            if (!SdlWindowTestHost.Dispatch(typeof(ResumeStartupTests), methodName: name, output: output))
            {
                InstalledGameGuard guard = new(InstalledSave.Root);
                play(output);
                guard.Verify();
            }
            return;
        }

        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(ResumeStartupTests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(ResumeStartupTests)}.{name}");
        start.ArgumentList.Add("/logger:console;verbosity=detailed");
        start.Environment[CaseVariable] = name;
        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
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
}

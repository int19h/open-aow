using System.Diagnostics;
using System.Runtime.CompilerServices;
using Aow.Game.Host;
using Aow.Game.Saves;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class LinuxSignalTests(ITestOutputHelper output)
{
    private const string CaseVariable = "AOW_SIGNAL817_CASE";
    private const string UserVariable = "AOW_SIGNAL817_USER";

    [SdlWindowFact]
    public Task SigtermWritesTheResumeAndEndsNormally() => RunAlone(Play);

    private static void Play()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }
        string user = Environment.GetEnvironmentVariable(UserVariable) ?? Path.Combine(Path.GetTempPath(), $"openaow-signal-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(user);
        new JsonSettingsStore(user).Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
        string staged = InstalledSave.Stage(user);
        using SdlHost host = new(InstalledSave.Root, userDirectory: user, scale: 1, fullscreen: false, hidden: true, vsync: false);
        RtlHost.InstallHost(host);
        using MainForm form = MainForm.Create(host.Display, mute: true, audioOutput: false, allowsResume: true);
        form.UI.FileDialogWindow.LastFileName = staged;
        GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
        Run(form, count: 12);
        form.UI.Engine.Hooks.SuppressAI = true;
        form.UI.NewTurnDialog.Window.Visible = false;
        Run(form, count: 4);
        if (!ResumeSave.CanWrite(form.UI.Engine, hasOpenDialog: false))
        {
            throw new InvalidOperationException("The signal test game cannot be saved.");
        }
        Console.WriteLine("READY");
        form.Run();
        string resume = Path.Combine(user, "Save", ResumeSave.FileName);
        Console.WriteLine($"RESUME={File.Exists(resume)}");
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private async Task RunAlone(Action play, [CallerMemberName] string name = "")
    {
        if (Environment.GetEnvironmentVariable(CaseVariable) == name)
        {
            if (!SdlWindowTestHost.Dispatch(typeof(LinuxSignalTests), methodName: name, output: output))
            {
                InstalledGameGuard guard = new(InstalledSave.Root);
                play();
                guard.Verify();
            }
            return;
        }
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        string user = Environment.GetEnvironmentVariable(UserVariable) ?? Path.Combine(Path.GetTempPath(), $"openaow-signal-parent-{Guid.NewGuid():N}");
        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(LinuxSignalTests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(LinuxSignalTests)}.{name}");
        start.ArgumentList.Add("/logger:console;verbosity=detailed");
        start.Environment[CaseVariable] = name;
        start.Environment[UserVariable] = user;
        using Process process = Process.Start(start)!;
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(120));
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        string? readiness = null;
        string remaining = "", errors = "";
        try
        {
            readiness = await process.StandardOutput.ReadLineAsync(timeout.Token);
            while (readiness is not null && !readiness.Contains("READY", comparisonType: StringComparison.Ordinal))
            {
                readiness = await process.StandardOutput.ReadLineAsync(timeout.Token);
            }
            if (readiness is null)
            {
                string failure = await process.StandardOutput.ReadToEndAsync() + await stderr;
                throw new InvalidOperationException($"The signal child did not become ready. {failure}");
            }

            Process.Start("kill", arguments: $"-TERM {process.Id}")!.WaitForExit();
            remaining = await process.StandardOutput.ReadToEndAsync();
            errors = await stderr;
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        string log = string.Join('\n', readiness, remaining, errors);
        output.WriteLine(log);
        Assert.Equal(0, process.ExitCode);
        Assert.Contains("RESUME=True", log, comparisonType: StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(user, "Save", ResumeSave.FileName)), userMessage: log);
    }
}

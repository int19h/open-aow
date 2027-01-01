using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public abstract class IsolatedGameTestBase(ITestOutputHelper output)
{
    private const string CaseVariable = "AOW_ISOLATED_GAME_CASE";

    private protected async Task RunAlone(Action<MainForm, StringBuilder> play, [CallerMemberName] string name = "")
    {
        MethodInfo method = GetType().GetMethod(name, bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"The isolated test method {GetType().FullName}.{name} does not exist.");
        if (method.GetParameters().Length != 0)
        {
            throw new InvalidOperationException($"The isolated test method {GetType().FullName}.{name} has parameters. Isolated tests have no parameters.");
        }

        string testName = $"{GetType().FullName}.{name}";
        if (Environment.GetEnvironmentVariable(CaseVariable) == testName)
        {
            Play(play);
            return;
        }

        DirectoryInfo results = Directory.CreateTempSubdirectory("openaow-isolated-results-");
        try
        {
            ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("vstest");
            start.ArgumentList.Add(GetType().Assembly.Location);
            start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName={testName}");
            start.ArgumentList.Add("/logger:console;verbosity=detailed");
            start.ArgumentList.Add("/logger:trx;LogFileName=result.trx");
            start.ArgumentList.Add($"/ResultsDirectory:{results.FullName}");
            start.Environment[CaseVariable] = testName;
            using Process process = Process.Start(start)!;
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(240));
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
            string resultPath = Path.Combine(results.FullName, "result.trx");
            Assert.True(process.ExitCode == 0 && File.Exists(resultPath), userMessage: $"The isolated child failed. {log}");
            XDocument document = XDocument.Load(resultPath);
            XNamespace ns = document.Root!.Name.Namespace;
            List<XElement> records = [.. document.Descendants(ns + "UnitTestResult")];
            Assert.True(records.Count == 1, userMessage: $"The isolated child returned {records.Count} results for {testName}. {log}");
            XElement result = records[0];
            string? outcome = result.Attribute("outcome")?.Value;
            string reason = result.Descendants(ns + "Message").FirstOrDefault()?.Value ?? "";
            Assert.True(result.Attribute("testName")?.Value == testName && outcome == "Passed",
                userMessage: $"The isolated child result for {testName} is {result.Attribute("testName")?.Value}, {outcome}. {reason} {log}");
        }
        finally
        {
            results.Delete(recursive: true);
        }
    }

    private static void Play(Action<MainForm, StringBuilder> play)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-isolated-");
        StringBuilder report = new();
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: user.FullName);
            RtlHost.InstallHost(new QuietHost(InstalledSave.Root, files));
            HeadlessDisplayHost display = new(user.FullName, width: 640, height: 480) { CaptureWhen = static () => false };
            using MainForm form = MainForm.Create(display, argument: InstalledSave.Stage(user.FullName), mute: true, audioOutput: false);
            LegacyApplication.MessageHandler = text => report.AppendLine($"message: {text}");
            Run(form, count: 10);
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 5);
            play(form, report);
        }
        finally
        {
            Console.WriteLine(report);
            user.Delete(recursive: true);
        }
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    internal sealed class QuietHost(string gameRoot, LayeredFileSystem files) : IRtlHost, IDialogService, IClock
    {
        public IFileSystem Files => files;
        public IDialogService Dialogs => this;
        public IClock Clock => this;
        public ISettingsStore Settings { get; } = Quiet();
        public string ExecutableName { get; } = files.ExpandPath(Path.Combine(gameRoot, "AoW.exe"));
        public string GameRoot { get; } = gameRoot;
        public DateTime Now => new(year: 2020, month: 1, day: 2, hour: 3, minute: 4, second: 5, kind: DateTimeKind.Utc);
        public uint TickCount => 0;
        public double ElapsedMilliseconds => 0;

        public void WaitMilliseconds(int milliseconds) => ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        public int Show(DialogRequest request) => request.DefaultResult;

        private static MemorySettingsStore Quiet()
        {
            MemorySettingsStore settings = new();
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Music Enabled", value: false);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Sound Effects Enabled", value: false);
            return settings;
        }
    }
}

using Microsoft.Extensions.Logging;

namespace Aow.Rtl.Tests;

/// <summary>
/// Issue 727. The desktop names the full path. A phone names the postmortem save as the files
/// list shows it and leaves the log place out of the drawing message.
/// </summary>
public sealed class ErrorMessageTests
{
    [Fact]
    public void TheDesktopNamesFullPathsAndThePhoneLeavesTheLogPlaceOut()
    {
        string saved = Path.Combine(Path.GetTempPath(), "container", "Postmortem", "Postmortem20261226-120000.oasg");
        string logPath = Path.Combine(Path.GetTempPath(), "Library", "Application Support", "OpenAoW", "openaow.log");
        string phoneSave = "Postmortem/Postmortem20261226-120000.oasg";
        string desktopInput = "The game hit an error and continued. A postmortem save was written to " + saved + ".";
        string phoneInput = "The game hit an error and continued. A postmortem save was written to " + phoneSave + ".";
        string desktopDraw = "The game hit an error while drawing and left that part out. The detail is in " + logPath + ".";
        string phoneDraw = "The game hit an error while drawing and left that part out.";

        using (RtlHost.IsolatePlayerSeesFiles(sees: true))
        {
            Assert.Equal(desktopInput, ShowInput(saved, out string logged));
            Assert.Contains(saved, logged, comparisonType: StringComparison.Ordinal);
            Assert.Equal(desktopDraw, ShowDraw(logPath));
            Assert.Equal("The game hit an error and continued. The postmortem save failed.", ShowFailedSave());
        }

        using (RtlHost.IsolatePlayerSeesFiles(sees: false))
        {
            Assert.Equal(phoneInput, ShowInput(saved, out string logged));
            Assert.Contains(saved, logged, comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain(phoneSave, logged, comparisonType: StringComparison.Ordinal);
            Assert.Equal(phoneDraw, ShowDraw(logPath));
            Assert.Equal("The game hit an error and continued. The postmortem save failed.", ShowFailedSave());
        }
    }

    [Fact]
    public void OnlyTheIosEntrySaysThePlayerDoesNotSeeTheFiles()
    {
        string ios = Read("src", "Ios", "Program.cs");
        string android = Read("src", "Android", "GameStart.cs");
        string desktop = Read("src", "Aow", "Program.cs");
        Assert.Contains("playerSeesFiles: false", ios, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("playerSeesFiles:", android, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("playerSeesFiles:", desktop, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("OperatingSystem.IsIOS", ios, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("OperatingSystem.IsAndroid", android, comparisonType: StringComparison.Ordinal);
    }

    private static string ShowInput(string saved, out string logged)
    {
        using IDisposable scope = InputFault.IsolateForTests();
        using CollectingLoggerFactory factory = new();
        using IDisposable logs = RtlHost.IsolateLoggerFactory(factory);
        string? shown = null;
        InputFault.WritePostmortem = () => saved;
        InputFault.ShowMessage = text => shown = text;
        InputFault.NoteIgnored(new InvalidOperationException("probe"));
        logged = string.Join('\n', values: factory.Messages);
        return shown ?? "";
    }

    private static string ShowFailedSave()
    {
        using IDisposable scope = InputFault.IsolateForTests();
        string? shown = null;
        InputFault.WritePostmortem = () => null;
        InputFault.ShowMessage = text => shown = text;
        InputFault.NoteIgnored(new InvalidOperationException("probe"));
        return shown ?? "";
    }

    private static string ShowDraw(string logPath)
    {
        using IDisposable scope = DrawFault.IsolateForTests();
        DrawFault.Reporting = true;
        DrawFault.LogPath = logPath;
        string? shown = null;
        DrawFault.ShowMessage = text => shown = text;
        try
        {
            throw new InvalidOperationException("draw");
        }
        catch (Exception error)
        {
            Assert.True(DrawFault.Record(error, itemKind: "Probe"));
        }

        DrawFault.ShowPending();
        return shown ?? "";
    }

    private static string Read(params string[] parts)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !(File.Exists(Path.Combine(root.FullName, "Directory.Build.props")) && Directory.Exists(Path.Combine(root.FullName, "src"))))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string path = root.FullName;
        foreach (string part in parts)
        {
            path = Path.Combine(path, part);
        }

        return File.ReadAllText(path);
    }

    private sealed class CollectingLoggerFactory : ILoggerFactory
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messages = new();

        public string[] Messages => [.. _messages];

        public ILogger CreateLogger(string categoryName) => new Collector(_messages);

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        private sealed class Collector(System.Collections.Concurrent.ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => messages.Enqueue(formatter(state, exception));
        }
    }
}

using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Aow.Platform;

namespace Aow.Rtl.Tests;

/// <summary>
/// A read keeps the session copy. A write reads the file first, and an outside edit whose bytes
/// differ from the last read or write is reloaded before the write is applied, so the edit survives.
/// </summary>
public sealed class SettingsFileTests
{
    [Fact]
    public void AnOutsideEditSurvivesTheNextWriteAndStaysHiddenUntilThen()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));

        string path = Path.Combine(probe.Root, "settings.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        root["Email/Name"] = new JsonObject
        {
            ["kind"] = "string",
            ["value"] = "kept",
        };
        File.WriteAllText(path, contents: root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) + "\n");

        Assert.Null(store.Read("Email/Name"));
        store.Write("Video/Width", value: 640);
        Assert.Equal("kept", store.Read("Email/Name"));
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
        Assert.Contains("kept", File.ReadAllText(path), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidJsonKeepsTheSessionCopyAndWritesFromIt()
    {
        using ProbeDirectory probe = new();
        using ListLog log = new();
        using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        File.WriteAllText(path, contents: "{ not json\n");
        store.Write("Video/Width", value: 640);
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
        Assert.Contains(log.Warnings, warning => warning.Contains(path, comparisonType: StringComparison.Ordinal) && warning.Contains("not adopted", comparisonType: StringComparison.Ordinal));
        Assert.Equal(File.ReadAllBytes(path), Snapshot(store));
    }

    [Fact]
    public void ADeletedSettingsFileKeepsTheSessionCopy()
    {
        using ProbeDirectory probe = new();
        using ListLog log = new();
        using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        File.Delete(path);
        store.Write("Video/Width", value: 640);
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
        Assert.Contains(log.Warnings, warning => warning.Contains(path, comparisonType: StringComparison.Ordinal) && warning.Contains("missing", comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.Equal(File.ReadAllBytes(path), Snapshot(store));
    }

    [Fact]
    public void AnUnreadableSettingsFileKeepsTheSessionCopy()
    {
        using ProbeDirectory probe = new();
        using ListLog log = new();
        using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        using FileStream locked = new(path, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None);
        Exception? error = Record.Exception(() => store.Write("Video/Width", value: 800));
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Contains(log.Warnings, warning => warning.Contains(path, comparisonType: StringComparison.Ordinal));
        Assert.True(error is null or IOException or UnauthorizedAccessException);
    }

    [Fact]
    public void ADecodeFailureOfOutsideBytesIsNotAdopted()
    {
        (string Label, string Body)[] cases =
        [
            ("object-without-kind", """{"General/Language":{}}"""),
            ("root-array", "[]"),
            ("root-number", "1"),
            ("kind-mismatch", """{"General/Language":{"kind":"nope","value":1}}"""),
            ("out-of-range", """{"General/Language":{"kind":"integer","value":999999999999}}"""),
            ("rectangle-three", """{"General/rectangles/1":{"kind":"rectangle","value":[1,2,3]}}"""),
            ("rectangle-five", """{"General/rectangles/1":{"kind":"rectangle","value":[1,2,3,4,5]}}"""),
            ("rectangle-text", """{"General/rectangles/1":{"kind":"rectangle","value":[1,2,"no",4]}}"""),
        ];
        List<string> thrown = [];
        foreach ((string label, string body) in cases)
        {
            using ProbeDirectory probe = new();
            using ListLog log = new();
            using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
            JsonSettingsStore store = new(probe.Root);
            store.Write("General/Language", value: 2);
            string path = Path.Combine(probe.Root, "settings.json");
            File.WriteAllText(path, contents: body);
            Exception? error = Record.Exception(() => store.Write("Video/Width", value: 640));
            if (error is not null)
            {
                thrown.Add($"{label}: {error.GetType().Name}");
            }

            Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
            if (error is null)
            {
                Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
                Assert.Contains(log.Warnings, warning => warning.Contains(path, comparisonType: StringComparison.Ordinal) && warning.Contains("not adopted", comparisonType: StringComparison.Ordinal));
            }
        }

        Assert.Empty(thrown);
        foreach ((string label, string body) in cases)
        {
            using ProbeDirectory probe = new();
            using ListLog log = new();
            using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
            string path = Path.Combine(probe.Root, "settings.json");
            File.WriteAllText(path, contents: body);
            byte[] kept = File.ReadAllBytes(path);
            JsonSettingsStore store = new(probe.Root);
            Assert.Null(store.Read("General/Language"));
            Assert.True(log.Warnings.Exists(warning => warning.Contains(path, comparisonType: StringComparison.Ordinal) && warning.Contains("not adopted", comparisonType: StringComparison.Ordinal)), userMessage: label);
            Assert.Equal(kept, Snapshot(store));
            store.Write("Video/Width", value: 640);
            Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
            Assert.Equal(kept, File.ReadAllBytes(path + ".rejected"));
            Assert.NotEqual(kept, File.ReadAllBytes(path));
            _ = label;
        }
    }

    [Fact]
    public void ALockedFileWarnsOnceAndIsNotReplaced()
    {
        using ProbeDirectory probe = new();
        using ListLog log = new();
        using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        byte[] kept = File.ReadAllBytes(path);
        using FileStream locked = new(path, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None);
        Exception? error = Record.Exception(() => store.Write("Video/Width", value: 800));
        Assert.Null(error);
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Equal(800, Assert.IsType<int>(store.Read("Video/Width")));
        string warning = Assert.Single(log.Warnings);
        Assert.Contains(path, warning, comparisonType: StringComparison.Ordinal);
        Assert.Contains("not adopted", warning, comparisonType: StringComparison.Ordinal);
        Assert.Null(store.TakeUnreadFile());
        locked.Dispose();
        Assert.Equal(kept, File.ReadAllBytes(path));
    }

    [Fact]
    public void AValueThatWaitedForALockedFileGoesIntoTheOutsideEdit()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        using (FileStream locked = new(path, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None))
        {
            store.Write("Video/Width", value: 800);
            locked.SetLength(0);
            locked.Write("""{"General/Language":3,"Video/Width":640,"Email/Name":"kept"}"""u8);
        }

        store.Write("Video/Height", value: 600);
        JsonSettingsStore next = new(probe.Root);
        Assert.Equal([3, 800, 600, "kept"], new[] { "General/Language", "Video/Width", "Video/Height", "Email/Name" }.Select(next.Read));
    }

    [Fact]
    public void ALockedFileAtConstructionStartsEmptyAndIsNeverWritten()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore seed = new(probe.Root);
        seed.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        byte[] kept = File.ReadAllBytes(path);
        JsonSettingsStore store;
        using (FileStream locked = new(path, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None))
        {
            _ = locked;
            using ListLog log = new();
            using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
            store = new(probe.Root);
            Assert.Null(store.Read("General/Language"));
            string warning = Assert.Single(log.Warnings);
            Assert.Contains(path, warning, comparisonType: StringComparison.Ordinal);
            Assert.Contains("not adopted", warning, comparisonType: StringComparison.Ordinal);
            Assert.False(File.Exists(path + ".rejected"));
        }

        // The values of this session are defaults, also after the lock is gone.
        store.Write("General/Language", value: 1);
        Assert.Equal(1, store.Read("General/Language"));
        Assert.Equal(path, store.TakeUnreadFile());
        Assert.Null(store.TakeUnreadFile());
        Assert.Equal(kept, File.ReadAllBytes(path));
        Assert.Equal(2, new JsonSettingsStore(probe.Root).Read("General/Language"));
    }

    [Fact]
    public void ACleanReplacementOfARefusedBodyKeepsTheRefusedBytesForTheRejectedCopy()
    {
        using ProbeDirectory cleanProbe = new();
        JsonSettingsStore cleanStore = new(cleanProbe.Root);
        cleanStore.Write("General/Language", value: 2);
        byte[] clean = File.ReadAllBytes(Path.Combine(cleanProbe.Root, "settings.json"));

        using ProbeDirectory probe = new();
        string path = Path.Combine(probe.Root, "settings.json");
        File.WriteAllText(path, contents: "{ not");
        byte[] refused = File.ReadAllBytes(path);
        using ListLog log = new();
        using IDisposable isolated = RtlHost.IsolateLoggerFactory(log);
        JsonSettingsStore store = new(probe.Root);
        Assert.Null(store.Read("General/Language"));
        Assert.Contains(log.Warnings, warning => warning.Contains(path, comparisonType: StringComparison.Ordinal) && warning.Contains("not adopted", comparisonType: StringComparison.Ordinal));
        File.WriteAllBytes(path, bytes: clean);
        store.Write("Video/Width", value: 640);

        Assert.Equal(640, Assert.IsType<int>(store.Read("Video/Width")));
        Assert.Equal(2, Assert.IsType<int>(store.Read("General/Language")));
        Assert.Equal(refused, File.ReadAllBytes(path + ".rejected"));
        Assert.NotEqual(refused, File.ReadAllBytes(path));
    }

    /// <summary>Issue 800. The copy is there before the player changes a setting, and the player hears of it once.</summary>
    [Fact]
    public void ARefusedFileIsCopiedAtTheStartAndNamedOnce()
    {
        using ProbeDirectory probe = new();
        string path = Path.Combine(probe.Root, "settings.json");
        File.WriteAllText(path, contents: "{ not");
        ISettingsStore store = new JsonSettingsStore(probe.Root);
        Assert.Equal("{ not", File.ReadAllText(path + ".rejected"));
        Assert.Equal((path, path + ".rejected"), store.TakeRefusedFile());
        Assert.Null(store.TakeRefusedFile());
        store.Write("Video/Width", value: 640);
        Assert.Null(store.TakeRefusedFile());
        ISettingsStore next = new JsonSettingsStore(probe.Root);
        Assert.Null(next.TakeRefusedFile());
        Assert.Equal(640, next.Read("Video/Width"));
    }

    /// <summary>Issue 800. Each run with another damaged file keeps another copy. Equal bytes need no new one.</summary>
    [Fact]
    public void ALaterRefusedFileLeavesTheOlderCopiesAsTheyAre()
    {
        using ProbeDirectory probe = new();
        string path = Path.Combine(probe.Root, "settings.json");
        foreach (string body in new[] { "{ first", "{ second", "{ third", "{ first" })
        {
            File.WriteAllText(path, contents: body);
            new JsonSettingsStore(probe.Root).Write("Video/Width", value: 640);
        }

        Assert.Equal(
            ["settings.json", "settings.json.rejected", "settings.json.rejected-2", "settings.json.rejected-3"],
            Directory.GetFiles(probe.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(["{ first", "{ second", "{ third"], new[] { ".rejected", ".rejected-2", ".rejected-3" }.Select(suffix => File.ReadAllText(path + suffix)));
    }

    /// <summary>Issue 800. An edit of the player that the game refuses during the run is kept too.</summary>
    [Fact]
    public void ARefusedOutsideEditIsCopiedBeforeTheFileIsReplaced()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        File.WriteAllText(path, contents: "{ edit");
        store.Write("Video/Width", value: 640);
        Assert.Equal("{ edit", File.ReadAllText(path + ".rejected"));
        Assert.Equal((path, path + ".rejected"), store.TakeRefusedFile());
        Assert.Equal(2, new JsonSettingsStore(probe.Root).Read("General/Language"));
    }

    /// <summary>Issue 800. The value of a refused write is valid in the run, and the next write brings it into the file.</summary>
    [Fact]
    public void AValueStaysWhenTheFileCannotBeReplaced()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore store = new(probe.Root);
        store.Write("Video/Width", value: 640);
        string path = Path.Combine(probe.Root, "settings.json");
        byte[] old = File.ReadAllBytes(path);
        using (new KeptFile(path))
        {
            if (!KeptFile.IsEffective)
            {
                return;
            }

            store.Write("Video/Width", value: 800);
            Assert.Equal(800, store.Read("Video/Width"));
            Assert.Equal(old, File.ReadAllBytes(path));
        }

        store.Write("Video/Height", value: 600);
        JsonSettingsStore next = new(probe.Root);
        Assert.Equal([800, 600], new[] { "Video/Width", "Video/Height" }.Select(next.Read));
    }

    [Fact]
    public void TheSnapshotIsTheBytesJustWritten()
    {
        using ProbeDirectory probe = new();
        JsonSettingsStore store = new(probe.Root);
        store.Write("General/Language", value: 2);
        string path = Path.Combine(probe.Root, "settings.json");
        byte[] written = File.ReadAllBytes(path);
        Assert.Equal(written, Snapshot(store));
        Assert.Equal(written, Encoding.UTF8.GetBytes(File.ReadAllText(path)));
    }

    [Fact]
    public void RectangleTextUsesInvariantNumbersUnderACustomCulture()
    {
        using ProbeDirectory probe = new();
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo custom = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        custom.NumberFormat.NegativeSign = "~";
        try
        {
            CultureInfo.CurrentCulture = custom;
            JsonSettingsStore store = new(probe.Root);
            store.Write("General/rectangles/1", value: "-10,20,640,480");
            Assert.Equal("-10,20,640,480", store.Read("General/rectangles/1"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static byte[] Snapshot(JsonSettingsStore store)
    {
        System.Reflection.FieldInfo field = typeof(JsonSettingsStore).GetField("_snapshot", bindingAttr: System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The settings snapshot field is missing.");
        return Assert.IsType<byte[]>(field.GetValue(obj: store));
    }

    // A file that can be read and not replaced: a handle that shares the read on Windows, a folder without the right to write elsewhere.
    private sealed class KeptFile : IDisposable
    {
        private readonly string _folder;
        private readonly FileStream? _handle;
        private readonly UnixFileMode _mode;

        public KeptFile(string file)
        {
            _folder = Path.GetDirectoryName(file)!;
            if (OperatingSystem.IsWindows())
            {
                _handle = new(file, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.Read);
            }
            else
            {
                _mode = File.GetUnixFileMode(_folder);
                File.SetUnixFileMode(_folder, mode: UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
        }

        public static bool IsEffective => OperatingSystem.IsWindows() || !Environment.IsPrivilegedProcess;

        public void Dispose()
        {
            _handle?.Dispose();
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_folder, mode: _mode);
            }
        }
    }

    private sealed class ListLog : Microsoft.Extensions.Logging.ILoggerFactory
    {
        public List<string> Warnings { get; } = [];

        public void AddProvider(Microsoft.Extensions.Logging.ILoggerProvider provider)
        {
        }

        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new WarningLogger(Warnings);

        public void Dispose()
        {
        }

        private sealed class WarningLogger(List<string> warnings) : Microsoft.Extensions.Logging.ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => logLevel == Microsoft.Extensions.Logging.LogLevel.Warning;

            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
                {
                    warnings.Add(formatter(state, exception));
                }
            }
        }
    }
}

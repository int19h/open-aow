using System.Collections.Concurrent;
using System.Reflection;
using Aow.Engine.Nodes;
using Aow.Game.Events;
using Aow.Game.Net;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 723. A turn sent from the real save dialog in a fresh folder lands in EmailOut with the
/// extension the receiver looks for. A folder that does not open gets no name.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class EmailTurnFolderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "open-aow-email-turn-" + Guid.NewGuid().ToString("N"));

    public EmailTurnFolderTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_directory, "root"));
        _ = Directory.CreateDirectory(Path.Combine(_directory, "user", "Save"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void ATurnGoesToEmailOutAndTheReceiverFindsIt()
    {
        UseLayers();
        using DialogFixture fixture = new();
        string user = Path.Combine(_directory, "user");
        string emailOut = Path.Combine(user, "EmailOut");
        string startup = GameStartup();
        EngineFixture.Engine.StartupDirectory = startup;
        SaveGameEventLog save = new(null, holder: EngineFixture.Engine)
        {
            Directory = startup + "EmailOut\\",
            DefaultName = "Duel",
            Title = "Send the turn",
        };

        FileDialogWindow.ShowSaveGameEvent(fixture.Dialog, eventLog: save, done: null);
        fixture.Dialog.OpenbutClick();

        Assert.Equal("Duel.asg", save.FileName);
        Assert.True(Directory.Exists(emailOut));
        File.WriteAllBytes(Path.Combine(emailOut, save.FileName), bytes: [1, 2, 3]);
        Assert.True(RtlHost.Files.SetCurrentDirectory(".."));
        IReadOnlyList<RtlFileEntry> found = RtlHost.Files.FindEntries(path: @"EmailOut\*.asg", attributes: DelphiFiles.FileAttributeDirectory);
        Assert.Contains(found, entry => string.Equals(entry.Name, "Duel.asg", comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.False(File.Exists(Path.Combine(user, "Save", "Duel.oasg")));
    }

    [Fact]
    public void ASaveOffersNoNameWhenTheFolderDoesNotOpen()
    {
        UseLayers();
        using DialogFixture fixture = new();
        string blocked = Path.Combine(_directory, "user", "EmailOut");
        File.WriteAllText(blocked, contents: "not a folder");
        SaveGameEventLog save = new(null, holder: EngineFixture.Engine)
        {
            Directory = blocked.TrimEnd(Path.DirectorySeparatorChar) + "\\",
            DefaultName = "Duel",
            Title = "Send the turn",
        };

        FileDialogWindow.ShowSaveGameEvent(fixture.Dialog, eventLog: save, done: null);

        Assert.Equal("", fixture.Dialog.SaveFileNameEdit.Text);
        Assert.Equal("", save.FileName);
    }

    [Fact]
    public void AClosedFolderShowsNoListAndNoPath()
    {
        WriteSave();
        File.WriteAllText(Path.Combine(_directory, "user", "EmailOut"), contents: "not a folder");
        UseLayers();
        using DialogFixture fixture = new();
        EngineFixture.Engine.StartupDirectory = GameStartup();
        fixture.Dialog.FindFiles();
        Assert.True(fixture.Dialog.Files.Count > 0);
        Assert.NotEqual("", fixture.Dialog.PathEdit.Text);
        SaveGameEventLog save = new(null, holder: EngineFixture.Engine)
        {
            Directory = EngineFixture.Engine.StartupDirectory + "EmailOut\\",
            DefaultName = "Duel",
            Title = "Send the turn",
        };

        FileDialogWindow.ShowSaveGameEvent(fixture.Dialog, eventLog: save, done: null);

        Assert.Equal("", fixture.Dialog.PathEdit.Text);
        Assert.Equal(0, fixture.Dialog.Files.Count);
        Assert.Equal(0, fixture.Dialog.Directories.Count);
    }

    [Fact]
    public void AClosedCustomFolderShowsNoListAndNoPath()
    {
        WriteSave();
        UseLayers();
        using DialogFixture fixture = new();
        EngineFixture.Engine.StartupDirectory = GameStartup();
        fixture.Dialog.FindFiles();
        Assert.True(fixture.Dialog.Files.Count > 0);
        fixture.Dialog.Mode = FileDialogMode.SelectMap;
        fixture.Dialog.LastFileName = "";

        fixture.Dialog.FileDialogShow();

        Assert.Equal("", fixture.Dialog.PathEdit.Text);
        Assert.Equal(0, fixture.Dialog.Files.Count);
        Assert.Equal(0, fixture.Dialog.Directories.Count);
    }

    [Fact]
    public void AClosedEmailInShowsNoListAndNoPath()
    {
        WriteSave();
        File.WriteAllText(Path.Combine(_directory, "user", "EmailIn"), contents: "not a folder");
        UseLayers();
        using DialogFixture fixture = new();
        EngineFixture.Engine.StartupDirectory = GameStartup();
        fixture.Dialog.FindFiles();
        Assert.True(fixture.Dialog.Files.Count > 0);
        MultiWindow multi = fixture.Ui.Add(new MultiWindow(fixture.Ui));

        fixture.Dialog.SaveFileNameEdit.Text = "Old.asg";
        fixture.Dialog.FileNameEdit.Text = "Old.asg";

        multi.LoadPBEMGameBtnClick();

        Assert.Equal("", fixture.Dialog.PathEdit.Text);
        Assert.Equal("", fixture.Dialog.SaveFileNameEdit.Text);
        Assert.Equal("", fixture.Dialog.FileNameEdit.Text);
        Assert.Equal(0, fixture.Dialog.Files.Count);
        Assert.Equal(0, fixture.Dialog.Directories.Count);
        string directory = fixture.Dialog.Directory;
        fixture.Dialog.Mode = FileDialogMode.Load;
        fixture.Dialog.OpenbutClick();
        Assert.Equal("", fixture.Dialog.SaveFileNameEdit.Text);
        Assert.Equal(directory, fixture.Dialog.Directory);
        Assert.Equal(0, fixture.Dialog.Files.Count);
        Assert.Equal(0, fixture.Dialog.Directories.Count);
    }

    [Fact]
    public void ARefusedEmailIndexLeavesTheStartWithTheFileInTheLog()
    {
        UseLayers();
        string startup = GameStartup();
        string previousStartup = EngineFixture.Engine.StartupDirectory;
        const string serialKey = @"\Software\Triumph Studios\Age of Wonders\General\Serial number";
        ISettingsStore settings = RtlHost.Settings ?? throw new InvalidOperationException("The settings store is missing.");
        object? previousSerial = settings.Read(serialKey);
        string fileName = startup + @"EmailIn\egames.pfs";
        try
        {
            EngineFixture.Engine.StartupDirectory = startup;
            Assert.True(RtlHost.Files.CreateDirectory(startup + @"EmailIn\"));
            byte[] garbage = "not-an-email-index"u8.ToArray();
            using (Stream created = RtlHost.Files.Open(fileName, mode: FileOpenMode.Create))
            {
                created.Write(garbage);
            }

            int crc = EngineServices.GetCrc32(garbage, size: garbage.Length);
            EngineFixture.Engine.Registry.WriteEmailGamesCrc(crc);
            Assert.Equal(crc, EngineFixture.Engine.Registry.ReadEmailGamesCrc());
            Assert.True(RtlHost.Files.FileExists(fileName));
            using CollectingLoggerFactory logs = new();
            using (RtlHost.IsolateLoggerFactory(logs))
            {
                EngineFixture.Engine.EmailGames.Load();
                Assert.Equal(1, EngineFixture.Engine.EmailGames.CreateUniqueLocalId());
                Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Text.Contains("egames.pfs", comparisonType: StringComparison.Ordinal));
            }
        }
        finally
        {
            EngineFixture.Engine.StartupDirectory = previousStartup;
            settings.Write(serialKey, value: previousSerial ?? "none");
            _ = RtlHost.Files.DeleteFile(fileName);
        }
    }

    [Fact]
    public void AChecksumMismatchNamesTheEmailIndexAndLeavesItUnloaded()
    {
        UseLayers();
        string startup = GameStartup();
        string previousStartup = EngineFixture.Engine.StartupDirectory;
        const string serialKey = @"\Software\Triumph Studios\Age of Wonders\General\Serial number";
        ISettingsStore settings = RtlHost.Settings ?? throw new InvalidOperationException("The settings store is missing.");
        object? previousSerial = settings.Read(serialKey);
        string fileName = startup + @"EmailIn\egames.pfs";
        try
        {
            EngineFixture.Engine.StartupDirectory = startup;
            Assert.True(RtlHost.Files.CreateDirectory(startup + @"EmailIn\"));
            byte[] garbage = "not-an-email-index"u8.ToArray();
            using (Stream created = RtlHost.Files.Open(fileName, mode: FileOpenMode.Create))
            {
                created.Write(garbage);
            }

            int crc = EngineServices.GetCrc32(garbage, size: garbage.Length);
            EngineFixture.Engine.Registry.WriteEmailGamesCrc(crc + 1);
            using CollectingLoggerFactory logs = new();
            using (RtlHost.IsolateLoggerFactory(logs))
            {
                EngineFixture.Engine.EmailGames.Load();
                Assert.Equal(1, EngineFixture.Engine.EmailGames.CreateUniqueLocalId());
                Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Text.Contains("egames.pfs", comparisonType: StringComparison.Ordinal) && entry.Text.Contains("The checksum does not match.", comparisonType: StringComparison.Ordinal));
            }
        }
        finally
        {
            EngineFixture.Engine.StartupDirectory = previousStartup;
            settings.Write(serialKey, value: previousSerial ?? "none");
            _ = RtlHost.Files.DeleteFile(fileName);
        }
    }

    /// <summary>Issue 800. An index that was not read is never written over, and the player hears of it at the start.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEmailIndexThatWasNotReadStaysAsItIsUntilThePlayerTakesItAway(bool isFolderRefused)
    {
        UseIndex((file, index) =>
        {
            byte[] kept = File.ReadAllBytes(file);
            string[] messages;
            if (isFolderRefused)
            {
                using RefusedPath refused = new(Path.GetDirectoryName(file)!);
                if (!RefusedPath.IsEffective)
                {
                    return;
                }

                messages = LoadWithMessages(index);
            }
            else
            {
                using FileStream locked = new(file, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None);
                messages = LoadWithMessages(index);
            }

            Assert.Equal([PortMessage.Format(PortText.EmailIndexUnread, arguments: [file])], messages);
            _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
            Assert.Equal(kept, File.ReadAllBytes(file));
            Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
            Assert.Empty(LoadWithMessages(index));
            Assert.Equal(2, index.CreateUniqueLocalId());

            using (new FileStream(file, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None))
            {
                _ = LoadWithMessages(index);
            }

            File.Delete(file);
            index.Save();
            Assert.True(File.Exists(file));
        });
    }

    /// <summary>
    /// Issue 800. An index with another checksum, or without a saved one, moves aside at the start. The player hears where it
    /// is, and the next start is quiet.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARefusedEmailIndexMovesAsideAndThePlayerHearsOfItOnce(bool isChecksumMissing)
    {
        UseIndex((file, index) =>
        {
            byte[] kept = File.ReadAllBytes(file);
            SpoilChecksum(isMissing: isChecksumMissing);
            string text = isChecksumMissing ? PortText.EmailIndexForeign : PortText.EmailIndexDamaged;
            Assert.Equal([PortMessage.Format(text, arguments: [file + ".rejected"])], LoadWithMessages(index));
            Assert.Equal(1, index.CreateUniqueLocalId());
            Assert.Equal(kept, File.ReadAllBytes(file + ".rejected"));
            Assert.Empty(LoadWithMessages(index));
            _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
            Assert.Empty(LoadWithMessages(index));
            Assert.Equal(2, index.CreateUniqueLocalId());
            Assert.Equal(kept, File.ReadAllBytes(file + ".rejected"));
        });
    }

    /// <summary>Issue 800. Each start with another refused index keeps another copy. Equal bytes need no new one.</summary>
    [Fact]
    public void ALaterRefusedEmailIndexLeavesTheOlderCopyAsItIs()
    {
        UseIndex((file, index) =>
        {
            byte[] first = File.ReadAllBytes(file);
            SpoilChecksum(isMissing: false);
            _ = LoadWithMessages(index);
            _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
            byte[] second = File.ReadAllBytes(file);
            SpoilChecksum(isMissing: false);
            string[] messages = LoadWithMessages(index);
            _ = index.CreateEmailGame("newer", emailAddress: "new@example.invalid");
            Assert.Equal([first, second], new[] { ".rejected", ".rejected-2" }.Select(suffix => File.ReadAllBytes(file + suffix)));
            Assert.Equal([PortMessage.Format(PortText.EmailIndexDamaged, arguments: [file + ".rejected-2"])], messages);

            File.WriteAllBytes(file, bytes: first);
            _ = LoadWithMessages(index);
            Assert.Equal([file + ".rejected", file + ".rejected-2"], Directory.GetFiles(Path.GetDirectoryName(file)!).Order(StringComparer.Ordinal));
        });
    }

    /// <summary>Issue 800. A checksum that is unknown only in this run is no reason to put the index aside.</summary>
    [Fact]
    public void AnEmailIndexStaysWhileTheSettingsFileIsUnread()
    {
        UseIndex((file, index) =>
        {
            byte[] kept = File.ReadAllBytes(file);
            ISettingsStore settings = RtlHost.Settings!;
            GameSettings registry = EngineFixture.Engine.Registry;
            int checksum = registry.ReadEmailGamesCrc();
            try
            {
                SpoilChecksum(isMissing: true);
                RtlHost.Settings = new UnreadSettings();
                Assert.Equal([PortMessage.Format(PortText.EmailIndexWithoutSettings, arguments: [file])], LoadWithMessages(index));
                _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
                Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
                Assert.Equal(kept, File.ReadAllBytes(file));
            }
            finally
            {
                RtlHost.Settings = settings;
                registry.WriteEmailGamesCrc(checksum);
            }

            Assert.Empty(LoadWithMessages(index));
            Assert.Equal(2, index.CreateUniqueLocalId());
        });
    }

    /// <summary>Issue 800. The index of the original game in the installation is not the file that a write replaces.</summary>
    [Fact]
    public void ARefusedEmailIndexOfTheInstallationStaysAndTheListIsWritten()
    {
        UseIndex((file, index) =>
        {
            string installed = Path.Combine(_directory, "root", "EmailIn", "egames.pfs");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(installed)!);
            File.Move(file, destFileName: installed);
            byte[] kept = File.ReadAllBytes(installed);
            SpoilChecksum(isMissing: true);
            // The file service reads the folder of the installation once.
            UseLayers();
            Assert.Equal("root", RtlHost.Files.Layer($@"{EngineFixture.Engine.StartupDirectory}EmailIn\egames.pfs"));
            Assert.Empty(LoadWithMessages(index));
            _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
            Assert.Equal(kept, File.ReadAllBytes(installed));
            Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
            Assert.Empty(LoadWithMessages(index));
            Assert.Equal(2, index.CreateUniqueLocalId());
        });
    }

    /// <summary>Issue 800. A list that cannot be written is named once, the old file stays whole, and the exit writes the list.</summary>
    [Fact]
    public void AnEmailIndexThatCannotBeWrittenIsNamedOnceAndWrittenLater()
    {
        UseIndex((file, index) =>
        {
            byte[] old = File.ReadAllBytes(file);
            Assert.Empty(LoadWithMessages(index));
            using (new KeptFile(file))
            {
                if (!KeptFile.IsEffective)
                {
                    return;
                }

                string[] messages = MessagesOf(() =>
                {
                    _ = index.CreateEmailGame("new", emailAddress: "new@example.invalid");
                    _ = index.CreateEmailGame("newer", emailAddress: "new@example.invalid");
                    index.SaveAgain();
                });
                Assert.Equal([PortMessage.Format(PortText.EmailIndexNotWritten, arguments: [file])], messages);
                Assert.Equal(old, File.ReadAllBytes(file));
            }

            Assert.Empty(MessagesOf(index.SaveAgain));
            Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
            Assert.Empty(LoadWithMessages(index));
            Assert.Equal(4, index.CreateUniqueLocalId());
        });
    }

    private static void SpoilChecksum(bool isMissing)
    {
        GameSettings registry = EngineFixture.Engine.Registry;
        registry.WriteEmailGamesCrc(isMissing ? 0 : registry.ReadEmailGamesCrc() ^ 1);
    }

    private static string[] LoadWithMessages(EmailGameControl index) => MessagesOf(index.Load);

    private static string[] MessagesOf(Action action)
    {
        List<string> messages = [];
        Action<string> previous = LegacyApplication.MessageHandler;
        LegacyApplication.MessageHandler = messages.Add;
        try
        {
            action();
        }
        finally
        {
            LegacyApplication.MessageHandler = previous;
        }

        return [.. messages];
    }

    private sealed class UnreadSettings : ISettingsStore
    {
        public bool IsFileUnread => true;

        public object? Read(string key) => null;

        public void Write(string key, object value)
        {
        }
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

    // An index with one game in EmailIn of the player, and an index object that has not read it.
    private void UseIndex(Action<string, EmailGameControl> body)
    {
        UseLayers();
        string previousStartup = EngineFixture.Engine.StartupDirectory;
        const string serialKey = @"\Software\Triumph Studios\Age of Wonders\General\Serial number";
        ISettingsStore settings = RtlHost.Settings ?? throw new InvalidOperationException("The settings store is missing.");
        object? previousSerial = settings.Read(serialKey);
        try
        {
            EngineFixture.Engine.StartupDirectory = GameStartup();
            Assert.True(RtlHost.Files.CreateDirectory($@"{EngineFixture.Engine.StartupDirectory}EmailIn\"));
            using EmailGameControl first = new(null) { Holder = EngineFixture.Engine };
            _ = first.CreateEmailGame("old", emailAddress: "old@example.invalid");
            using EmailGameControl index = new(null) { Holder = EngineFixture.Engine };
            body(RtlHost.Files.HostPath($@"{EngineFixture.Engine.StartupDirectory}EmailIn\egames.pfs"), index);
        }
        finally
        {
            EngineFixture.Engine.StartupDirectory = previousStartup;
            settings.Write(serialKey, value: previousSerial ?? "none");
        }
    }

    [Fact]
    public void AnEmailIndexThatDoesNotOpenLeavesTheStartWithTheFileInTheLog()
    {
        UseLayers();
        string startup = GameStartup();
        string previousStartup = EngineFixture.Engine.StartupDirectory;
        const string serialKey = @"\Software\Triumph Studios\Age of Wonders\General\Serial number";
        ISettingsStore settings = RtlHost.Settings ?? throw new InvalidOperationException("The settings store is missing.");
        object? previousSerial = settings.Read(serialKey);
        string fileName = startup + @"EmailIn\egames.pfs";
        IFileSystem layered = RtlHost.Files;
        try
        {
            EngineFixture.Engine.StartupDirectory = startup;
            Assert.True(layered.CreateDirectory(startup + @"EmailIn\"));
            using (Stream created = layered.Open(fileName, mode: FileOpenMode.Create))
            {
                created.Write("not-an-email-index"u8);
            }

            RtlHost.Files = new EmailIndexRefusal(layered);
            EngineFixture.Engine.Registry.WriteEmailGamesCrc(0);
            using CollectingLoggerFactory logs = new();
            using (RtlHost.IsolateLoggerFactory(logs))
            {
                EngineFixture.Engine.EmailGames.Load();
                Assert.Equal(1, EngineFixture.Engine.EmailGames.CreateUniqueLocalId());
                Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Text.Contains("egames.pfs", comparisonType: StringComparison.Ordinal) && entry.Text.Contains("Cannot open file", comparisonType: StringComparison.Ordinal));
            }
        }
        finally
        {
            RtlHost.Files = layered;
            EngineFixture.Engine.StartupDirectory = previousStartup;
            settings.Write(serialKey, value: previousSerial ?? "none");
            _ = layered.DeleteFile(fileName);
        }
    }

    private void WriteSave()
        => File.WriteAllBytes(Path.Combine(_directory, "user", "Save", "kept.asg"), bytes: [1]);

    private static string GameStartup()
    {
        LayeredFileSystem files = (LayeredFileSystem)RtlHost.Files;
        return files.VirtualDrive + "\\";
    }

    private void UseLayers()
    {
        RtlHost.Files = new LayeredFileSystem(Path.Combine(_directory, "root"), userDirectory: Path.Combine(_directory, "user"));
        Assert.True(RtlHost.Files.SetCurrentDirectory("Save"));
    }

    private sealed class DialogFixture : IDisposable
    {
        private bool _destroyed;

        internal DialogFixture()
        {
            Owner = new Component();
            Ui = new UIContext(EngineFixture.Engine);
            _ = Ui.Add(new General(Ui));
            Dialog = Ui.Add(new FileDialogWindow(Ui));
            DialogControls.Fill(Dialog, Owner);
            typeof(FileDialogWindow).GetProperty(nameof(FileDialogWindow.Window))!.SetValue(Dialog, value: new Window(Owner));
            SetProperty(Dialog, name: "Drives", value: new DelphiStringList());
            SetProperty(Dialog, name: "Directories", value: new DelphiStringList());
            SetProperty(Dialog, name: "Files", value: new DelphiStringList<FileTime>());
            Dialog.Directory = RtlHost.Files.CurrentDirectory;
        }

        internal Component Owner { get; }
        internal UIContext Ui { get; }
        internal FileDialogWindow Dialog { get; }

        public void Dispose()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;
            Dialog.FileDialogWindowDestroy();
            _ = typeof(FileDialogWindow).GetMethod("ReleaseAttempt", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(Dialog, parameters: null);
            Dialog.Dispose();
            Owner.Dispose();
        }

        private static void SetProperty(object target, string name, object? value)
        {
            PropertyInfo property = target.GetType().GetProperty(name, bindingAttr: BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("The property " + name + " is missing.");
            property.SetValue(target, value);
        }
    }

    private readonly record struct LogEntry(LogLevel Level, string Text);

    private sealed class CollectingLoggerFactory : ILoggerFactory
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public LogEntry[] Entries => [.. _entries];

        public ILogger CreateLogger(string categoryName) => new Collector(_entries);

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        private sealed class Collector(ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue(new LogEntry(Level: logLevel, Text: formatter(state, exception)));
        }
    }

    private sealed class EmailIndexRefusal(IFileSystem inner) : DelegatingFileSystem(inner)
    {
        public override Stream Open(string path, FileOpenMode mode)
            => path.Contains("egames.pfs", comparisonType: StringComparison.OrdinalIgnoreCase)
                ? throw new IOException("The e-mail index cannot be opened.")
                : base.Open(path, mode: mode);
    }
}

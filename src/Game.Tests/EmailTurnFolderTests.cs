using System.Reflection;
using Aow.Game.Events;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;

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
        SaveGameEventLog save = new(null, holder: EngineFixture.Engine)
        {
            Directory = emailOut.TrimEnd(Path.DirectorySeparatorChar) + "\\",
            DefaultName = "Duel",
            Title = "Send the turn",
        };

        FileDialogWindow.ShowSaveGameEvent(fixture.Dialog, eventValue: save, done: null);
        fixture.Dialog.OpenbutClick();

        Assert.Equal("Duel.asg", save.FileName);
        Assert.True(Directory.Exists(emailOut));
        File.WriteAllBytes(Path.Combine(emailOut, save.FileName), bytes: [1, 2, 3]);
        Assert.True(RtlHost.Files.SetCurrentDirectory(".."));
        IReadOnlyList<RtlFileEntry> found = RtlHost.Files.FindEntries(path: @"EmailOut\*.asg", attributes: DelphiFiles.faDirectory);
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

        FileDialogWindow.ShowSaveGameEvent(fixture.Dialog, eventValue: save, done: null);

        Assert.Equal("", fixture.Dialog.SaveFileNameEdit.Text);
        Assert.Equal("", save.FileName);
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
            Ui.Dispose();
        }

        private static void SetProperty(object target, string name, object? value)
        {
            PropertyInfo property = target.GetType().GetProperty(name, bindingAttr: BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("The property " + name + " is missing.");
            property.SetValue(target, value);
        }
    }
}

using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Graphics;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 798. Delete sits to the right of Cancel, clear of Load and Save, at every size and in the five languages.
/// </summary>
public sealed class FileDialogDeleteLayoutTests
{
    private static readonly (int Width, int Height)[] s_sizes = [(1133, 744), (800, 600), (852, 393), (640, 480), (640, 320)];

    private static readonly GameSettings.Language[] s_languages =
    [
        GameSettings.Language.English,
        GameSettings.Language.German,
        GameSettings.Language.French,
        GameSettings.Language.Spanish,
        GameSettings.Language.Italian,
    ];

    [InstalledFact]
    public void TheDeleteButtonFitsEverySizeAndLanguage()
    {
        foreach (GameSettings.Language language in s_languages)
        {
            string tag = language.ToString().ToLowerInvariant();
            WindowLayoutCheck.Boot(width: 1133, height: 744, language: language, body: (form, host) =>
            {
                host.CursorShown = false;
                for (int i = 0; i < s_sizes.Length; i++)
                {
                    (int width, int height) = s_sizes[i];
                    if (i > 0)
                    {
                        WindowLayoutCheck.Resize(form, width, height);
                    }

                    Open(form, item: 0);
                    Check(form, mode: "load", tag: tag, width: width, height: height, language: language);
                    Open(form, item: 1);
                    Check(form, mode: "save", tag: tag, width: width, height: height, language: language);
                    form.UI.FileDialogWindow.Window.Visible = false;
                }
            });
        }
    }

    private static void Open(MainForm form, int item)
    {
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        dialog.Window.Visible = false;
        Menu disk = Menu(form.UI.PopupWindows, name: "DiskMenu");
        disk.SelectedItem = item;
        form.UI.PopupWindows.DiskMenuSelect(disk);
        Assert.True(dialog.Window.Visible);
    }

    private static void Check(MainForm form, string mode, string tag, int width, int height, GameSettings.Language language)
    {
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        Button open = dialog.OpenButton;
        Button delete = dialog.DeleteButton;
        UIComponent cancel = (UIComponent)dialog.FindComponent("CancelBut")!;
        string place = $"{language} {mode} {width}x{height} window {dialog.Window.WinWidth} open {open.WinLeft} cancel {cancel.WinLeft} delete {delete.WinLeft}";
        Assert.True(dialog.Window.WinWidth == 532, userMessage: place);
        Assert.True(open.WinLeft < cancel.WinLeft && cancel.WinLeft < delete.WinLeft, userMessage: place);
        UIComponent knot = (UIComponent)dialog.FindComponent("CeltD")!;
        int cancelRight = cancel.WinLeft + cancel.WinWidth;
        int knotRight = knot.WinLeft + knot.WinWidth;
        Assert.True(knot.WinLeft - cancelRight is >= 0 and <= 2, userMessage: place + " knot " + knot.WinLeft);
        Assert.True(delete.WinLeft - knotRight is >= 0 and <= 2, userMessage: place + " delete " + delete.WinLeft);
        Assert.True(delete.WinLeft - (open.WinLeft + open.WinWidth) >= 48, userMessage: place);
        Assert.Equal(new Color(72, 48, 24), delete.TextColor);
        Assert.Equal(open.WinWidth, delete.WinWidth);
        Assert.Equal(open.WinHeight, delete.WinHeight);
        Assert.True(delete.WinWidth >= 48 && delete.WinHeight > 0, userMessage: place);
        Assert.InRange(delete.WinLeft, low: 0, high: dialog.Window.WinWidth - delete.WinWidth);
        Assert.InRange(delete.WinTop, low: 0, high: dialog.Window.WinHeight - delete.WinHeight);
        Assert.Equal(Word(language), delete.Text);
        Assert.True(delete.Visible);
        WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: $"delete-{mode}-{tag}");
    }

    [InstalledFact]
    public void TheButtonOnAPlayerSaveAndTheQuestionAndTheListAfterDelete()
    {
        (int Width, int Height)[] sizes = [(1133, 744), (852, 393), (640, 320)];
        GameSettings.Language[] languages = [GameSettings.Language.English, GameSettings.Language.German];
        foreach (GameSettings.Language language in languages)
        {
            string tag = language.ToString().ToLowerInvariant();
            WindowLayoutCheck.Boot(width: 1133, height: 744, language: language, body: (form, host) =>
            {
                host.CursorShown = false;
                for (int i = 0; i < sizes.Length; i++)
                {
                    (int width, int height) = sizes[i];
                    if (i > 0)
                    {
                        WindowLayoutCheck.Resize(form, width, height);
                    }

                    WritePlayerSaves();
                    Open(form, item: 0);
                    FileDialogWindow dialog = form.UI.FileDialogWindow;
                    Select(dialog, name: "zz-one.oasg");
                    Assert.Equal(Color.Black, dialog.DeleteButton.TextColor);
                    Assert.True(dialog.DeleteButton.CaptureInput);
                    WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: $"on-selected-{tag}");

                    dialog.AskToDelete();
                    MessageDialog message = form.UI.MessageDialog;
                    Assert.True(message.Window.Visible);
                    Assert.Contains("zz-one.oasg", message.MessageMemo.Items.Text);
                    WindowLayoutCheck.Draw(form, pictureName: $"on-question-{tag}");

                    message.YesBtnClick();
                    Assert.True(dialog.FileList.Items.IndexOf("zz-one.oasg") < 0);
                    Assert.True(dialog.FileList.Items.IndexOf("zz-two.oasg") >= 0);
                    Assert.True(dialog.DeleteButton.CaptureInput);
                    WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: $"on-after-{tag}");
                    dialog.Window.Visible = false;

                    dialog.Mode = FileDialogMode.SelectMap;
                    dialog.Window.Visible = true;
                    Assert.False(dialog.DeleteButton.CaptureInput);
                    Assert.Equal(new Color(72, 48, 24), dialog.DeleteButton.TextColor);
                    Assert.True(dialog.DeleteButton.Visible);
                    WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: $"on-map-{tag}");
                    dialog.Window.Visible = false;
                }
            });
        }
    }

    private static void WritePlayerSaves()
    {
        string folder = Path.Combine(((LayeredFileSystem)RtlHost.Files).UserDirectory, "Save");
        _ = Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "zz-one.oasg"), bytes: [1]);
        File.WriteAllBytes(Path.Combine(folder, "zz-two.oasg"), bytes: [2]);
    }

    private static void Select(FileDialogWindow dialog, string name)
    {
        int index = dialog.FileList.Items.IndexOf(name);
        Assert.True(index >= 0, userMessage: name);
        dialog.FileList.Selected = index;
        dialog.FileLBChange(dialog.FileList);
    }

    private static string Word(GameSettings.Language language) => language switch
    {
        GameSettings.Language.German => "Löschen",
        GameSettings.Language.French => "Supprimer",
        GameSettings.Language.Spanish => "Eliminar",
        GameSettings.Language.Italian => "Elimina",
        GameSettings.Language.English or GameSettings.Language.Auto or _ => "Delete",
    };

    private static Menu Menu(PopupWindows popups, string name)
        => Enumerable.Range(0, count: popups.ComponentCount).Select(index => popups.Components[index]).OfType<Menu>().Single(menu => menu.Name == name);
}

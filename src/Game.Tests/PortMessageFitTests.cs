using System.Reflection;
using Aow.Formats.Tree;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. The messages of the port in the message dialog and in the strip of the file dialog, in five languages at four
/// sizes of the image (deviations.md section 361). It starts the game itself, so it stays outside the Engine collection.
/// </summary>
public sealed class PortMessageFitTests(ITestOutputHelper output)
{
    private static readonly GameSettings.Language[] s_languages =
    [
        GameSettings.Language.English, GameSettings.Language.German, GameSettings.Language.French,
        GameSettings.Language.Italian, GameSettings.Language.Spanish,
    ];

    /// <summary>The message dialog has five rows and a scroll bar. Each message of the file dialog fits without the scroll bar.</summary>
    [InstalledFact]
    public void TheMessagesOfTheFileDialogFitTheirWindowsInFiveLanguages()
    {
        foreach (GameSettings.Language language in s_languages)
        {
            WindowLayoutCheck.Boot(width: 640, height: 480, language: language, body: (form, host) =>
            {
                host.CursorShown = false;
                foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    foreach (string text in new[] { PortText.SaveNameRefused, PortText.SaveFolderUnreadable, PortText.SaveNameUnreadable, PortText.FileNotOpened, PortText.NoHumanPlayer, PortText.CampaignWithoutMap, PortText.CampaignMapRefused })
                    {
                        string shown = PortMessage.Translate(text);
                        Assert.Equal(language == GameSettings.Language.English, actual: shown == text);
                        Invoke(form.UI.FileDialogWindow, method: "PresentFileError", shown + (text == PortText.SaveNameRefused ? "" : "\nCampaign of the North.oasg"));
                        CheckMemo(form, language: language, picture: $"message-{text.Length}", scrolls: false);
                    }

                    // A deep folder needs the scroll bar. The reason stands first, and the rows have the whole path.
                    string reason = PortMessage.Translate(PortText.SaveFolderUnreadable);
                    string folder = $@"\Player Name\{string.Join('\\', values: Enumerable.Repeat("a-deep-folder-name", count: 6))}\{new string('x', count: 78)}";
                    Assert.InRange(folder.Length, low: 200, high: 220);
                    Invoke(form.UI.FileDialogWindow, method: "PresentFileError", $"{reason}\n{folder}");
                    Memo memo = form.UI.MessageDialog.MessageMemo;
                    CheckMemo(form, language: language, picture: "deep-folder", scrolls: true);
                    string shownRows = string.Concat(memo.Lines);
                    Assert.Equal((reason + folder).Replace(" ", ""), shownRows.Replace(" ", ""));
                    Assert.Equal(reason, memo.Items[0]);

                    MessageDialog.ShowNotice(form.UI.MessageDialog, "", PortMessage.Translate(PortText.LanguageNextStart));
                    CheckMemo(form, language: language, picture: "language", scrolls: false);

                    DroppedObjectReport report = new("dropped.oacg");
                    for (int i = 0; i < 10; i++)
                    {
                        report.Dropped.Add(new DroppedObject("Unit", Path: $"root.Units[{i}]", Message: "unit resource missing", Error: new KeyNotFoundException()));
                    }

                    Assert.True(report.Report(form.UI));
                    Assert.Equal(PortMessage.FormatPlural(PortText.DroppedObjects, count: 10, arguments: [10]), form.UI.MessageDialog.MessageMemo.Items[0]);
                    Assert.Equal(PortMessage.Translate(PortText.FullDroppedList), form.UI.MessageDialog.MessageMemo.Items[^1]);
                    CheckMemo(form, language: language, picture: "dropped", scrolls: true);
                    CheckStrip(form, language: language);
                }
            });
        }
    }

    private static void Invoke(FileDialogWindow dialog, string method, params object?[] arguments)
        => _ = typeof(FileDialogWindow).GetMethod(method, bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dialog, parameters: arguments);

    private void CheckMemo(MainForm form, GameSettings.Language language, string picture, bool scrolls)
    {
        MessageDialog dialog = form.UI.MessageDialog;
        Assert.True(dialog.Window.Visible);
        WindowLayoutCheck.Draw(form, pictureName: $"{picture}-{language}");
        Memo memo = dialog.MessageMemo;
        int shownRows = memo.WinHeight / memo.ItemHeight;
        int neededRows = memo.Lines.Count;
        WindowManager manager = form.UI.General.Manager;
        int widest = Enumerable.Range(0, count: memo.Lines.Count).Max(index => memo.Font.GetTextWidth(memo.Lines[index]));
        string measurement = $"{language} {manager.WinWidth}x{manager.WinHeight} {picture} rows {neededRows} of {shownRows}, width {widest} of {memo.WinWidth}";
        output.WriteLine(measurement);
        Assert.True(widest <= memo.WinWidth, userMessage: measurement);
        Assert.True(scrolls ? memo.VerticalScrollBar!.Visible : neededRows <= shownRows, userMessage: measurement);
        dialog.Window.Visible = false;
    }

    // The preview of a file that does not open stands in the strip above the buttons, in rows without a scroll bar.
    private void CheckStrip(MainForm form, GameSettings.Language language)
    {
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        dialog.Mode = FileDialogMode.Load;
        dialog.Window.Visible = true;
        Invoke(dialog, method: "ShowPreviewError", "bad.oasg", null);
        WindowLayoutCheck.Draw(form, pictureName: $"strip-{language}");
        string[] rows = dialog.InlineRows(isScenario: false);
        output.WriteLine($"{language} strip {string.Join(" | ", values: rows)}");
        Assert.Equal($"{PortMessage.Translate(PortText.FileNotOpened)} bad.oasg", string.Join(' ', value: rows));
        dialog.Window.Visible = false;
    }
}

using System.Collections.Immutable;
using System.Reflection;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

// Issue 780. The menus, the faction choice and every memo, in German, French, Italian and Spanish.
public sealed class FormListPicture780Tests(ITestOutputHelper output)
{
    // One row is one overflow the original form already has. A third memo, or a longer text on one of these rows, fails.
    private readonly record struct KnownMemo(
        string Form,
        string Memo,
        ImmutableArray<GameSettings.Language> Languages,
        int RowsNeeded,
        int RowsShown,
        string Reason);

    private static readonly KnownMemo[] s_knownMemos =
    [
        new(
            "TSMTPDlg",
            Memo: "FailedMemo",
            Languages: [GameSettings.Language.German, GameSettings.Language.Spanish],
            RowsNeeded: 5,
            RowsShown: 4,
            Reason: "One row too long, as in the original."),
        new(
            "TTCUnit",
            Memo: "TargetMessage",
            Languages: [GameSettings.Language.German, GameSettings.Language.French, GameSettings.Language.Italian],
            RowsNeeded: 2,
            RowsShown: 1,
            Reason: "The frame leaves one row. The text is No Target Unit Selected."),
        new(
            "TTCUnit",
            Memo: "TargetMessage",
            Languages: [GameSettings.Language.Spanish],
            RowsNeeded: 3,
            RowsShown: 1,
            Reason: "The frame leaves one row. The text is No Target Unit Selected."),
        new(
            "TMultiWindow",
            Memo: "MessageMemo",
            Languages: [GameSettings.Language.German, GameSettings.Language.Italian],
            RowsNeeded: 4,
            RowsShown: 0,
            Reason: "The height of its frame leaves no row before the window is placed. It belongs to network play, which the port does not have."),
        new(
            "TMultiWindow",
            Memo: "MessageMemo",
            Languages: [GameSettings.Language.French, GameSettings.Language.Spanish],
            RowsNeeded: 2,
            RowsShown: 0,
            Reason: "The height of its frame leaves no row before the window is placed. It belongs to network play, which the port does not have."),
    ];

    [InstalledFact]
    public void MenusFactionChoiceAndMemosFitInEveryLanguage()
    {
        List<string> clipped = [];
        List<string> cut = [];
        HashSet<string> mailWarning = [];
        foreach (GameSettings.Language language in new[]
        {
            GameSettings.Language.French,
            GameSettings.Language.Italian,
            GameSettings.Language.Spanish,
            GameSettings.Language.German,
        })
        {
            WindowLayoutCheck.Boot(width: 640, height: 480, language: language, body: (form, _) =>
            {
                DrawFaction(form, language);
                DrawMenus(form, language, clipped);
                NoteMemos(form, language, cut, mailWarning);
                WindowLayoutCheck.Resize(form, width: 734, height: 372);
                DrawFaction(form, language);
                DrawMenus(form, language, clipped);
                NoteMemos(form, language, cut, mailWarning);
                if (language == GameSettings.Language.German)
                {
                    RunHandlers(form);
                }
            });
        }

        Assert.True(clipped.Count == 0, userMessage: string.Join('\n', values: clipped));
        Assert.True(cut.Count == 0, userMessage: string.Join('\n', values: cut));
        Assert.Equal(["German", "Spanish"], actual: mailWarning.Order(StringComparer.Ordinal));
    }

    private static void DrawFaction(MainForm form, GameSettings.Language language)
    {
        FactionSelectionWindow dialog = OpenFactions(form);
        string tag = language.ToString().ToLowerInvariant();
        ShowSide(form, dialog, keepers: true);
        CheckFaction(form, dialog, pictureName: $"faction-keepers-{tag}");
        dialog.LBackClick();
        Step(form, count: 20);
        ShowSide(form, dialog, keepers: false);
        CheckFaction(form, dialog, pictureName: $"faction-cult-{tag}");
        dialog.FactionPanel.Visible = false;
    }

    private void DrawMenus(MainForm form, GameSettings.Language language, List<string> clipped)
    {
        string tag = language.ToString().ToLowerInvariant();
        foreach (Menu menu in Menus(form.UI.PopupWindows))
        {
            menu.Visible = false;
        }

        foreach (Menu menu in Menus(form.UI.PopupWindows))
        {
            menu.IsHidden = false;
            menu.SetVisible(true);
            menu.SetWinLeft(20);
            menu.SetWinTop(20);
            TitleSceneSizeTests.Step(form);
            WindowLayoutCheck.Draw(form, pictureName: $"menu-{menu.Name}-{tag}");
            NoteMenu(menu, clipped);
            menu.Visible = false;
        }
    }

    [InstalledFact]
    public void VideoDialogFitsEveryLanguageAtDesktopAndPhoneSizes()
    {
        foreach (GameSettings.Language language in new[]
        {
            GameSettings.Language.English,
            GameSettings.Language.German,
            GameSettings.Language.French,
            GameSettings.Language.Italian,
            GameSettings.Language.Spanish,
        })
        {
            string tag = language.ToString().ToLowerInvariant();
            TitleSceneSizeTests.Boot(fullscreen: false, 1_920, 1_080, outputSize: (640, 480), language: language, body: (form, _) =>
            {
                form.UI.VideoDialog.ShowModes();
                WindowLayoutCheck.Draw(form, pictureName: $"video-desktop-{tag}");
            });
            TitleSceneSizeTests.Boot(fullscreen: false, 2_556, 1_179, outputSize: (2_556, 1_179), storedScale: 3,
                minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.Hidden, language: language,
                body: (form, _) =>
                {
                    form.UI.VideoDialog.ShowModes();
                    WindowLayoutCheck.Draw(form, pictureName: $"video-phone-{tag}");
                });
        }
    }

    private static void RunHandlers(MainForm form)
    {
        PopupWindows popups = form.UI.PopupWindows;
        Menu settings = Menu(popups, name: "SettingsMenu");
        settings.SelectedItem = 0;
        popups.SettingsMenuSelect(settings);
        Assert.True(form.UI.VideoDialog.Window.Visible);
        form.UI.VideoDialog.Window.Visible = false;
        settings.SelectedItem = 1;
        popups.SettingsMenuSelect(settings);
        Assert.True(form.UI.SoundDialog.Window.Visible);
        form.UI.SoundDialog.Window.Visible = false;
        settings.SelectedItem = 2;
        popups.SettingsMenuSelect(settings);
        Assert.True(form.UI.GamePlayDialog.Window.Visible);
        form.UI.GamePlayDialog.Window.Visible = false;
        settings.SelectedItem = 4;
        popups.SettingsMenuSelect(settings);
        Assert.True(form.UI.EmailSettingsDialog.Window.Visible);
        form.UI.EmailSettingsDialog.Window.Visible = false;
        settings.SelectedItem = 3;
        popups.SettingsMenuSelect(settings);

        Menu disk = Menu(popups, name: "DiskMenu");
        disk.SelectedItem = 0;
        popups.DiskMenuSelect(disk);
        Assert.Equal(FileDialogMode.Load, form.UI.FileDialogWindow.Mode);
        Assert.True(form.UI.FileDialogWindow.Window.Visible);
        form.UI.FileDialogWindow.Window.Visible = false;
        disk.SelectedItem = 1;
        popups.DiskMenuSelect(disk);
        Assert.Equal(FileDialogMode.Save, form.UI.FileDialogWindow.Mode);
        Assert.True(form.UI.FileDialogWindow.Window.Visible);
        form.UI.FileDialogWindow.Window.Visible = false;

        Menu end = Menu(popups, name: "EndMenu");
        bool confirmWasOpen = form.UI.ConfirmationDialog.Window.Visible;
        end.SelectedItem = 0;
        popups.EndMenuSelect(end);
        Assert.Equal(confirmWasOpen, actual: form.UI.ConfirmationDialog.Window.Visible);
        Assert.Equal(3, end.Items.Count);

        Menu combatEnd = Menu(popups, name: "TCEndMenu");
        combatEnd.SelectedItem = 0;
        popups.TCEndMenuSelect(combatEnd);
        Assert.True(form.UI.ConfirmationDialog.Window.Visible);
        form.UI.ConfirmationDialog.Window.Visible = false;

        if (form.UI.Engine.StrategicMapOrNull is not null)
        {
            Menu overviews = Menu(popups, name: "OverViewsMenu");
            overviews.SelectedItem = 0;
            popups.OverViewsMenuSelect(overviews);
            form.UI.WorldMap.Book.Visible = false;
        }
    }

    internal static int MenuTextRoom(Menu menu)
    {
        LibraryImage left = FramePiece(menu, offset: 3);
        LibraryImage right = FramePiece(menu, offset: menu is StartMenu ? 2 : 4);
        return menu.WinWidth - menu.BorderWidth - left.Width - right.Width;
    }

    private void NoteMenu(Menu menu, List<string> clipped)
    {
        if (menu.ImageLibraryFrame is null || menu.FontOrNull is null)
        {
            clipped.Add($"{menu.Name} has no frame or font");
            return;
        }

        int room = MenuTextRoom(menu);
        for (int index = 0; index < menu.Items.Count; index++)
        {
            string item = menu.Items[index];
            int width = menu.Font.GetTextWidth(item);
            output.WriteLine($"{menu.Name} [{index}] width {width} room {room} {item}");
            if (width > room)
            {
                clipped.Add($"{menu.Name} [{index}] width {width} room {room} {item}");
            }
        }
    }

    // The layout stores 480 rows. An open page on a lower image takes that image's height, the same
    // path SmallCampaignPagesTests uses. Measured at 734x372 the panel is 712 by 372.
    private static void CheckFaction(MainForm form, FactionSelectionWindow dialog, string pictureName)
    {
        WindowManager manager = form.UI.General.Manager;
        Assert.Equal(manager.WinHeight, actual: dialog.FactionPanel.WinHeight);
        Assert.True(dialog.FactionPanel.WinWidth <= manager.WinWidth && dialog.FactionPanel.WinLeft >= 0 && dialog.FactionPanel.WinTop >= 0);
        WindowLayoutCheck.Check(form, window: dialog.FactionPanel, pictureName);
    }

    private void NoteMemos(MainForm form, GameSettings.Language language, List<string> cut, HashSet<string> mailWarning)
    {
        FieldInfo shownRows = typeof(Memo).GetField(name: "_numberVisible", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
        HashSet<string> seen = [];
        bool networkMemoHasRows = false;
        foreach (Memo memo in Modules(form.UI).SelectMany(Descendants).OfType<Memo>())
        {
            if (memo.Items.Count == 0 || memo.FontOrNull is null)
            {
                continue;
            }

            memo.Validate();
            if (!memo.Valid)
            {
                continue;
            }

            memo.SetSize();
            if (memo.VerticalScrollBar is not null)
            {
                continue;
            }

            int shown = (int)shownRows.GetValue(memo)!;
            int needed = NeededRows(memo);
            string formName = FormName(memo);
            if (formName == "TMultiWindow" && memo.Name == "MessageMemo" && RowsWhenTheWindowIsOpen(form, memo, shownRows) > 0)
            {
                networkMemoHasRows = true;
                shown = (int)shownRows.GetValue(memo)!;
                needed = NeededRows(memo);
            }

            if (KnownRow(formName, memo: memo.Name, language: language) is { } known && !(networkMemoHasRows && known.Memo == "MessageMemo"))
            {
                if (shown == known.RowsShown && needed == known.RowsNeeded)
                {
                    _ = seen.Add(SeenKey(known, language));
                    if (known.Memo == "FailedMemo")
                    {
                        _ = mailWarning.Add(language.ToString());
                    }
                }
                else
                {
                    cut.Add($"{language} {formName}.{memo.Name} shows {shown} and needs {needed}. The known line shows {known.RowsShown} and needs {known.RowsNeeded}. {known.Reason}");
                }
            }
            else if (needed > shown)
            {
                cut.Add($"{language} {formName}.{memo.Name} shows {shown} and needs {needed} at {memo.WinWidth}x{memo.WinHeight}");
            }
        }

        foreach (KnownMemo known in s_knownMemos)
        {
            if (!known.Languages.Contains(language) || (networkMemoHasRows && known.Memo == "MessageMemo"))
            {
                continue;
            }

            if (!seen.Contains(SeenKey(known, language)))
            {
                cut.Add($"missing {language} {known.Form}.{known.Memo} shows {known.RowsShown} and needs {known.RowsNeeded}. {known.Reason}");
            }
        }
    }

    // The frame leaves no row at the size stored on the form. Open the window and, when that gives the memo
    // rows, keep that size. Otherwise put the memo back and keep the unplaced measurement.
    private int RowsWhenTheWindowIsOpen(MainForm form, Memo memo, FieldInfo shownRows)
    {
        if (memo.WindowOrNull is not Panel panel || panel.WindowOrNull is not Panel page)
        {
            output.WriteLine("MessageMemo has no window to open");
            return 0;
        }

        int left = memo.WinLeft;
        int top = memo.WinTop;
        int width = memo.WinWidth;
        int height = memo.WinHeight;
        bool panelVisible = panel.Visible;
        bool pageVisible = page.Visible;
        BaseWindow? host = page.WindowOrNull;
        bool hostVisible = host?.Visible ?? false;
        int pageTop = page.WinTop;
        int pageHeight = page.WinHeight;
        int shown = 0;
        try
        {
            host?.SetVisible(true);

            page.Visible = true;
            panel.Visible = true;
            page.Aligned = false;
            panel.Aligned = false;
            memo.Aligned = false;
            panel.Setup();
            TitleSceneSizeTests.Step(form);
            memo.SetSize();
            shown = (int)shownRows.GetValue(memo)!;
            output.WriteLine($"MessageMemo open shows {shown} at {memo.WinWidth}x{memo.WinHeight} from {width}x{height}");
        }
        finally
        {
            panel.Visible = panelVisible;
            page.WinTop = pageTop;
            page.WinHeight = pageHeight;
            page.Visible = pageVisible;
            host?.SetVisible(hostVisible);
        }

        if (shown > 0)
        {
            return shown;
        }

        memo.WinLeft = left;
        memo.WinTop = top;
        memo.WinWidth = width;
        memo.WinHeight = height;
        memo.SetSize();
        return shown;
    }

    private static int NeededRows(Memo memo)
    {
        int lastText = -1;
        for (int index = 0; index < memo.Lines.Count; index++)
        {
            if (memo.Lines[index].Trim().Length > 0)
            {
                lastText = index;
            }
        }

        return lastText + 1;
    }

    private static KnownMemo? KnownRow(string form, string memo, GameSettings.Language language)
    {
        foreach (KnownMemo known in s_knownMemos)
        {
            if (known.Form == form && known.Memo == memo && known.Languages.Contains(language))
            {
                return known;
            }
        }

        return null;
    }

    private static string SeenKey(KnownMemo known, GameSettings.Language language)
        => $"{known.Form}.{known.Memo}.{language}";

    private static string FormName(Memo memo)
    {
        string owner = OwnerName(memo);
        return owner switch
        {
            "SmtpDialog" => "TSMTPDlg",
            "CombatUnitInfo" => "TTCUnit",
            "MultiWindow" => "TMultiWindow",
            _ => owner,
        };
    }

    private static string OwnerName(Memo memo)
    {
        for (Component? owner = memo.Owner; owner is not null; owner = owner.Owner)
        {
            if (owner is DataModule)
            {
                return owner.GetType().Name;
            }
        }

        return memo.GetType().Name;
    }

    private static IEnumerable<Component> Modules(UIContext ui)
    {
        FieldInfo field = typeof(UIContext).GetField(name: "_modules", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
        return ((IEnumerable<DataModule?>)field.GetValue(ui)!).OfType<Component>();
    }

    private static IEnumerable<Component> Descendants(Component component)
    {
        yield return component;
        for (int index = 0; index < component.ComponentCount; index++)
        {
            foreach (Component child in Descendants(component.Components[index]))
            {
                yield return child;
            }
        }
    }

    private static void ShowSide(MainForm form, FactionSelectionWindow dialog, bool keepers)
    {
        if (keepers)
        {
            dialog.DarkPnlMouseDown(MouseButton.Left, shift: default, x: 0, y: 0);
        }
        else
        {
            dialog.LightPnlMouseDown(MouseButton.Left, shift: default, x: 0, y: 0);
        }

        Step(form, count: 20);
    }

    private static FactionSelectionWindow OpenFactions(MainForm form)
    {
        TitleSceneSizeTests.Step(form);
        form.UI.TitleScene.HideScene();
        _ = typeof(TitleScene).GetMethod(name: "ShowFactionSelection", bindingAttr: BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(obj: null, parameters: [form.UI.FactionSelectionWindow]);
        form.UI.TitleWindow.TitlePanel.Visible = false;
        Step(form, count: 2);
        return form.UI.FactionSelectionWindow;
    }

    private static void Step(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private static LibraryImage FramePiece(Menu menu, int offset)
    {
        Type draw = typeof(LibraryImage).Assembly.GetType("Aow.Game.Draw.Images.ImageDraw")!;
        MethodInfo required = draw.GetMethod(name: "Required", bindingAttr: BindingFlags.NonPublic | BindingFlags.Static)!;
        return (LibraryImage)required.Invoke(obj: null, parameters: [menu.ImageLibraryFrame, menu.ImageLibraryIndexFrame + offset])!;
    }

    private static IEnumerable<Menu> Menus(PopupWindows popups)
        => Enumerable.Range(0, count: popups.ComponentCount).Select(index => popups.Components[index]).OfType<Menu>();

    private static Menu Menu(PopupWindows popups, string name)
        => Menus(popups).Single(menu => menu.Name == name);
}

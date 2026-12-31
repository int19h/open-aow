using System.Reflection;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

// Issue 780. The menus and the faction choice in German and French, at the desktop size and at 734x372.
public sealed class FormListPicture780Tests(ITestOutputHelper output)
{
    [InstalledFact]
    public void GermanAndFrenchMenusAndFactionChoiceFit()
    {
        List<string> clipped = [];
        foreach (GameSettings.Language language in new[] { GameSettings.Language.French, GameSettings.Language.German })
        {
            WindowLayoutCheck.Boot(width: 640, height: 480, language: language, body: (form, _) =>
            {
                DrawFaction(form, language, clipped);
                DrawMenus(form, language, clipped);
                WindowLayoutCheck.Resize(form, width: 734, height: 372);
                DrawFaction(form, language, clipped);
                DrawMenus(form, language, clipped);
                if (language == GameSettings.Language.German)
                {
                    RunHandlers(form);
                }
            });
        }

        Assert.True(clipped.Count == 0, userMessage: string.Join('\n', values: clipped));
    }

    private void DrawFaction(MainForm form, GameSettings.Language language, List<string> clipped)
    {
        FactionSelectionWindow dialog = OpenFactions(form);
        string tag = language.ToString().ToLowerInvariant();
        ShowSide(form, dialog, keepers: true);
        DrawFitted(form, window: dialog.FactionPanel, pictureName: $"faction-keepers-{tag}");
        NoteMemo(dialog.LightTextMemo, label: $"{tag} LText", clipped);
        dialog.LBackClick();
        Step(form, count: 20);
        ShowSide(form, dialog, keepers: false);
        DrawFitted(form, window: dialog.FactionPanel, pictureName: $"faction-cult-{tag}");
        NoteMemo(dialog.DarkTextMemo, label: $"{tag} DText", clipped);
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

    private void NoteMenu(Menu menu, List<string> clipped)
    {
        if (menu.ImageLibraryFrame is null || menu.FontOrNull is null)
        {
            clipped.Add($"{menu.Name} has no frame or font");
            return;
        }

        LibraryImage left = FramePiece(menu, offset: 3);
        LibraryImage right = FramePiece(menu, offset: menu is StartMenu ? 2 : 4);
        int room = menu.WinWidth - menu.BorderWidth - left.Width - right.Width;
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

    private void NoteMemo(Memo memo, string label, List<string> clipped)
    {
        if (memo.FontOrNull is null)
        {
            clipped.Add($"{label} has no font");
            return;
        }

        int room = memo.WinWidth - (memo.BorderWidth * 2);
        for (int index = 0; index < memo.Items.Count; index++)
        {
            string item = memo.Items[index];
            if (item.Length == 0)
            {
                continue;
            }

            foreach (string word in item.Split(' '))
            {
                if (word.Length == 0)
                {
                    continue;
                }

                int width = memo.Font.GetTextWidth(word);
                if (width > room)
                {
                    clipped.Add($"{label} [{index}] word width {width} room {room} {word}");
                }
            }

            output.WriteLine($"{label} [{index}] width {memo.Font.GetTextWidth(item)} room {room} {item}");
        }
    }

    private void DrawFitted(MainForm form, BaseWindow window, string pictureName)
    {
        WindowManager manager = form.UI.General.Manager;
        if (window.WinWidth <= manager.WinWidth && window.WinHeight <= manager.WinHeight && window.WinLeft >= 0 && window.WinTop >= 0)
        {
            WindowLayoutCheck.Check(form, window, pictureName);
            return;
        }

        WindowLayoutCheck.Draw(form, pictureName);
        output.WriteLine($"{pictureName} panel {window.WinLeft},{window.WinTop} {window.WinWidth}x{window.WinHeight} image {manager.WinWidth}x{manager.WinHeight}");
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

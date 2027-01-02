using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 824. An image of another size leaves the windows beside the map open with what they show, and the small map is whole at once.</summary>
public sealed class SizeChangeWindows824Tests : SizeChangeTestBase
{
    [InstalledFact]
    public void TheOpenWindowsStayOpenAtThePlaceOfANewlyOpenedOne() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        ArmyHexSprite army = SeatedArmy(form);
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            foreach (Window[] opened in (Window[][])[[ui.RealmWindow.Window], [ui.MagicWindow.Window], [ui.ChatWindow.MainWindow], [ui.RealmWindow.Window, ui.ChatWindow.MainWindow], [ui.UnitWindow.MainWindow, ui.MagicWindow.Window]])
            {
                Turn(form, displayHost, size: start);
                SelectArmy(form, army);
                ui.General.SelectedUnit = army.Army.Units[0];
                Open(ui, windows: opened);
                TitleSceneSizeTests.Step(form);
                Window[] order = Order(ui, opened: opened);
                Turn(form, displayHost, size: end);
                string[] kept = Places(ui, opened: opened);
                Assert.Equal(order, Order(ui, opened: opened));
                Assert.True(ui.ControlWindow.MainWindow.Visible);

                // The place of the open window is the one that the same window gets when the player opens it here.
                Close(form, windows: opened);
                Open(ui, windows: opened);
                TitleSceneSizeTests.Step(form);
                Assert.Equal(Places(ui, opened: opened), kept);
                Close(form, windows: opened);
            }
        }
    });

    private static void Close(MainForm form, Window[] windows)
    {
        foreach (Window window in windows)
        {
            window.Visible = false;
        }

        TitleSceneSizeTests.Step(form);
    }

    private static void Open(UIContext ui, Window[] windows)
    {
        foreach (Window window in windows)
        {
            if (window == ui.UnitWindow.MainWindow)
            {
                ui.UnitWindow.ShowUnit();
            }
            else
            {
                window.Visible = true;
            }
        }
    }

    // The visible windows from the back to the front.
    private static Window[] Order(UIContext ui, Window[] opened)
        => [.. ui.General.Manager.Children.OfType<Window>().Where(window => window.Visible && opened.Contains(window))];

    private static string[] Places(UIContext ui, Window[] opened)
        => [.. opened.Append(ui.MapWindow.MainWindow).Append(ui.ControlWindow.MainWindow).Append(ui.ScannerWindow.MainWindow).Select(static window => $"{window.Owner?.GetType().Name} {window.Visible} {window.WinLeft},{window.WinTop} {window.WinWidth}x{window.WinHeight}")];

    [InstalledFact]
    public void TheWindowsKeepTheirTabTheirRowsTheSelectionAndTheTypedText() => BootWorld(1_366, 1_024, body: (form, displayHost) =>
    {
        UIContext ui = form.UI;
        RealmWindow realm = ui.RealmWindow;
        realm.Window.Visible = true;
        realm.HeaderTabs.Selected = (int)RealmWindow.OverviewTab.Cities;
        realm.UpdateOverview();
        // More cities than the list has rows.
        ListBox[] columns = [realm.CityNameList, realm.CityIncomeList, realm.CityEnchantmentList];
        foreach (ListBox column in columns)
        {
            for (int i = 0; i < 30; i++)
            {
                _ = column.Items.Add($"row {i}");
            }
        }

        TitleSceneSizeTests.Step(form);
        realm.CityScrollBar.Position = 11;
        realm.CityScrollBarChange();
        Assert.Equal(11, realm.CityScrollBar.Position);
        foreach (ListBox column in columns)
        {
            column.Selected = 12;
        }

        ui.ChatWindow.MainWindow.Visible = true;
        ui.ChatWindow.ChatEdit.Text = "half a sentence";
        ArmyHexSprite army = SeatedArmy(form);
        SelectArmy(form, army);
        ui.General.SelectedUnit = army.Army.Units[0];
        ui.UnitWindow.ShowUnit();
        ui.UnitWindow.SelectTab(UnitWindow.UnitTab.Information);
        TitleSceneSizeTests.Step(form);
        string tab = OpenTab();
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            Turn(form, displayHost, size: start);
            AssertContent();
            Turn(form, displayHost, size: end);
            AssertContent();
        }

        string OpenTab() => ui.UnitWindow.UnitTabs.Items[ui.UnitWindow.UnitTabs.Selected];

        void AssertContent()
        {
            Assert.True(realm.Window.Visible && ui.ChatWindow.MainWindow.Visible && ui.UnitWindow.MainWindow.Visible && ui.ControlWindow.MainWindow.Visible);
            Assert.Equal(RealmWindow.OverviewTab.Cities, realm.SelectedTab);
            Assert.Equal(tab, OpenTab());
            Assert.Equal("half a sentence", ui.ChatWindow.ChatEdit.Text);
            Assert.All(columns, static column => Assert.Equal((11, 12), (column.FirstShownItem, column.Selected)));
            Assert.Equal(11, realm.CityScrollBar.Position);
        }
    });

    [InstalledFact]
    public void TheUnitWindowOfABattleStaysOpen() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        StartBattle(form);
        CombatMap combatMap = ui.Engine.StrategicMap.CombatMap!;
        TacticalBattleUnitHexSprite unit = FirstUnit(combatMap);
        SelectUnit(combatMap, unit);
        ui.CombatUnitInfo.HeroSMapMouseDown(MouseButton.Left, shift: default, 1, 1);
        TitleSceneSizeTests.Step(form);
        string type = ui.UnitWindow.TypeValueLabel.Text;
        foreach ((_, (int, int) size) in SizePairs)
        {
            Turn(form, displayHost, size: size);
            Assert.True(ui.UnitWindow.MainWindow.Visible && ui.CombatUnitInfo.MainWindow.Visible && ui.CombatScanner.CombatScannerWindow.Visible, userMessage: $"{size}");
            Assert.Same(unit, ui.General.CombatUnit);
            Assert.Same(unit.Unit.Troop, ui.General.SelectedUnit);
            Assert.Equal(type, ui.UnitWindow.TypeValueLabel.Text);
            string kept = Places(ui, opened: [ui.UnitWindow.MainWindow])[0];
            Close(form, windows: [ui.UnitWindow.MainWindow]);
            ui.UnitWindow.ShowUnit();
            TitleSceneSizeTests.Step(form);
            Assert.Equal(Places(ui, opened: [ui.UnitWindow.MainWindow])[0], kept);
        }
    });

    // A window that the player moved keeps the place of the player, as the side panels do.
    [InstalledFact]
    public void AMovedWindowReturnsToThePlaceOfThePlayer() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        Window realm = form.UI.RealmWindow.Window;
        realm.Visible = true;
        TitleSceneSizeTests.Step(form);
        Drag(form, panel: realm, byX: 200, byY: -300);
        (int, int, int, int) place = (realm.WinLeft, realm.WinTop, realm.WinWidth, realm.WinHeight);
        Turn(form, displayHost, size: (800, 600));
        Assert.True(realm.Visible);
        Assert.InRange(realm.WinLeft + realm.WinWidth, low: 0, high: 800);
        Assert.InRange(realm.WinTop + realm.WinHeight, low: 0, high: 600 - TaskBarHeight);
        Turn(form, displayHost, size: (1_366, 1_024));
        Assert.Equal(place, (realm.WinLeft, realm.WinTop, realm.WinWidth, realm.WinHeight));
    });

    [InstalledFact]
    public void AMenuAtThePointerClosesAndAMenuOfTheBarFollowsItsButton() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        Menu banner = ui.UnitBanner.BannerMenu;
        (banner.WinLeft, banner.WinTop) = (900, 700);
        banner.Visible = true;
        ui.General.ToolTip.Visible = true;
        Menu barMenu = ui.General.Manager.Children.OfType<Menu>().First(static menu => menu.OwnerMenuBar is not null);
        MenuBar bar = barMenu.OwnerMenuBar!;
        bar.Selected = barMenu.OwnerItem;
        barMenu.Visible = true;
        TitleSceneSizeTests.Step(form);
        Turn(form, displayHost, size: (800, 600));
        Assert.False(banner.Visible || ui.General.ToolTip.Visible);
        Assert.True(barMenu.Visible);
        (int, int) place = (barMenu.WinLeft, barMenu.WinTop);
        barMenu.Visible = false;
        barMenu.Visible = true;
        TitleSceneSizeTests.Step(form);
        Assert.Equal((barMenu.WinLeft, barMenu.WinTop), place);
        Assert.InRange(barMenu.WinTop + barMenu.WinHeight, low: 1, high: 600);
    });

    // A window below a dialog gets no update, and the small map draws itself again in updates.
    [InstalledFact]
    public void TheSmallMapIsWholeInTheFirstPictureAfterTheChange() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        for (int i = 0; i < ScannerFrames; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        CheckSmallMap(form, displayHost, scanner: ui.ScannerWindow.Scanner);
        ui.RelationWindow.ShowRelations(ui.Engine.StrategicMap.SeatedPlayer);
        CheckSmallMap(form, displayHost, scanner: ui.ScannerWindow.Scanner);
        ui.RelationWindow.MainWindow.Visible = false;
        ui.CityScreen.ShowCity(SeatedCity(form));
        CheckSmallMap(form, displayHost, scanner: ui.ScannerWindow.Scanner);
        ui.CityScreen.Window.Visible = false;
        ui.General.Manager.OverlayPriority = 0;
        StartBattle(form);
        CheckSmallMap(form, displayHost, scanner: ui.CombatScanner.Scanner);
        ui.SoundDialog.Window.Visible = true;
        CheckSmallMap(form, displayHost, scanner: ui.CombatScanner.Scanner);
    });

    private static void CheckSmallMap(MainForm form, HeadlessDisplayHost displayHost, Scanner scanner)
    {
        foreach ((_, (int, int) size) in SizePairs)
        {
            Turn(form, displayHost, size: size);
            byte[] first = MapOf(scanner);
            SizedRectangle box = scanner.BoxRectangle;
            scanner.ShowView(form.UI.MapWindow.MapViewer);
            Assert.Equal(box, scanner.BoxRectangle);

            // The small map draws itself at once like this when a map opens.
            scanner.PreviousWidth = 0;
            scanner.Incremental = false;
            scanner.Sized = false;
            TitleSceneSizeTests.Step(form);
            Assert.True(first.AsSpan().SequenceEqual(MapOf(scanner)), userMessage: $"{size}");
            // The player has the map for a while before the next change.
            TitleSceneSizeTests.Step(form);
        }
    }

    private static byte[] MapOf(Scanner scanner)
    {
        Surface map = (Surface)MemberNames.Field(typeof(Scanner), name: "_mapSurface")!.GetValue(scanner)!;
        LockedSurface surface = map.Lock().SurfaceOrDefault;
        byte[] pixels = new byte[scanner.WinWidth * scanner.WinHeight * 2];
        for (int y = 0; y < scanner.WinHeight; y++)
        {
            surface.Data.AsSpan(surface.DataIndex + (y * surface.Pitch), length: scanner.WinWidth * 2).CopyTo(pixels.AsSpan(y * scanner.WinWidth * 2));
        }

        _ = map.Unlock();
        return pixels;
    }

    // Nothing but the map and its panels is open at the start of a game, which comes with another size than the title.
    [InstalledFact]
    public void AGameStartsWithoutTheseWindows() => BootWorld(1_366, 1_024, body: static form =>
    {
        UIContext ui = form.UI;
        Window[] windows = [ui.UnitWindow.MainWindow, ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow, ui.ControlWindow.MainWindow, ui.InfoWindow.MainWindow, ui.CombatUnitInfo.MainWindow];
        Assert.DoesNotContain(windows, static window => window.Visible);
    });

    // Reset Layout in the menu is the order of the player to close the windows. Only the size of the image no longer does it.
    [InstalledFact]
    public void TheMenuStillClosesTheWindows() => BootWorld(1_366, 1_024, body: static form =>
    {
        UIContext ui = form.UI;
        ui.RealmWindow.Window.Visible = true;
        ui.ChatWindow.MainWindow.Visible = true;
        ui.General.ResetLayout();
        Assert.False(ui.RealmWindow.Window.Visible || ui.ChatWindow.MainWindow.Visible);
    });

    // The file window is a dialog in the middle, so it is not with the windows beside the map.
    // SizeChangePages824Tests counts it, with Delete, among the windows it opens at each size.
    // A new size while the question is shown keeps the cover, and both windows keep the place they have when they open here.
    [InstalledFact]
    public void TheDeleteQuestionKeepsItsCoverAndTheFileWindowKeepsItsPlace() => BootWorld(1_366, 1_024, body: (form, displayHost) =>
    {
        string folder = Path.Combine(((LayeredFileSystem)RtlHost.Files).UserDirectory, "Save");
        _ = Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "zz-one.oasg"), bytes: [1]);
        OpenLoad(form);
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        SelectSave(dialog, name: "zz-one.oasg");
        dialog.AskToDelete();
        MessageDialog message = form.UI.MessageDialog;
        WindowManager manager = form.UI.General.Manager;
        int cover = message.Window.Priority;
        Assert.Equal(expected: cover, actual: manager.OverlayPriority);
        Assert.Equal(expected: cover, actual: manager.PendingOverlayPriority);

        (int, int)[] sizes = [(800, 600), (852, 393)];
        foreach ((int, int) size in sizes)
        {
            Turn(form, displayHost, size: size);
            Assert.True(dialog.Window.Visible && message.Window.Visible && message.YesNoPanel.Visible, userMessage: $"{size}");
            Assert.Equal(expected: cover, actual: manager.OverlayPriority);
            Assert.Equal(expected: cover, actual: manager.PendingOverlayPriority);
        }

        string filePlace = Box(dialog.Window);
        string questionPlace = Box(message.Window);
        string buttonPlace = Box(dialog.DeleteButton);
        message.NoBtnClick();
        dialog.Window.Visible = false;
        OpenLoad(form);
        SelectSave(dialog, name: "zz-one.oasg");
        dialog.AskToDelete();
        Assert.Equal(expected: filePlace, actual: Box(dialog.Window));
        Assert.Equal(expected: questionPlace, actual: Box(message.Window));
        Assert.Equal(expected: buttonPlace, actual: Box(dialog.DeleteButton));
        Assert.Equal(expected: cover, actual: manager.OverlayPriority);
        Assert.Equal(expected: cover, actual: manager.PendingOverlayPriority);
        Assert.True(File.Exists(Path.Combine(folder, "zz-one.oasg")));
    });

    private static void OpenLoad(MainForm form)
    {
        PopupWindows popups = form.UI.PopupWindows;
        Menu disk = Enumerable.Range(0, count: popups.ComponentCount).Select(index => popups.Components[index]).OfType<Menu>().Single(menu => menu.Name == "DiskMenu");
        disk.SelectedItem = 0;
        popups.DiskMenuSelect(disk);
        Assert.True(form.UI.FileDialogWindow.Window.Visible);
    }

    private static void SelectSave(FileDialogWindow dialog, string name)
    {
        int index = dialog.FileList.Items.IndexOf(name);
        Assert.True(index >= 0, userMessage: name);
        dialog.FileList.Selected = index;
        dialog.FileLBChange(dialog.FileList);
    }

    private static string Box(UIComponent control) => $"{control.WinLeft},{control.WinTop} {control.WinWidth}x{control.WinHeight}";
}

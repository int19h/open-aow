using Aow.Game.Combat;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

// Issue 792. The windows come back to the places of the player at the next start. A second boot with the settings of the
// first one is a restart.
public sealed partial class SidePanelStackTests
{
    private const string SettingsKey = @"\Software\Triumph Studios\Age of Wonders\";

    private static readonly (int Width, int Height)[] s_startImages = [(1_024, 768), (734, 372)];

    private static readonly WindowLayoutSlot[] s_panelSlots =
    [
        WindowLayoutSlot.Scanner, WindowLayoutSlot.Control, WindowLayoutSlot.Info, WindowLayoutSlot.PlayerInfo,
        WindowLayoutSlot.CombatScanner, WindowLayoutSlot.CombatUnit,
    ];

    [InstalledFact]
    public void AStartBringsEachMovedAndResizedPanelBack()
    {
        MemorySettingsStore settings = new();
        string[] moved = [];
        BootWorld(1_024, 768, settings: settings, body: (form, _) =>
        {
            MoveAllPanels(form);
            moved = Places(form);
        });
        Rect[] saved = SavedPanels(settings);
        Assert.DoesNotContain(default, collection: saved);

        // Each run saves its places again, so the second round starts from what the first one wrote.
        for (int i = 0; i < 2; i++)
        {
            foreach ((int width, int height) in s_startImages)
            {
                BootWorld(width, height, settings: settings, body: (form, displayHost) =>
                {
                    if (height < WindowManager.FullImageHeight)
                    {
                        AssertStack(form, panels: [form.UI.ScannerWindow.MainWindow, form.UI.PlayerInfoWindow.MainWindow], openPanel: 0, width: WorldWidth);
                        ResizeWindow(form, displayHost, 1_024, 768);
                    }

                    Assert.Equal(moved, actual: Places(form));
                });
                Assert.Equal(saved, actual: SavedPanels(settings));
            }
        }
    }

    [InstalledFact]
    public void APanelIsOnASmallerImageAndReturnsWithTheLargerOne()
    {
        MemorySettingsStore settings = new();
        string[] moved = [];
        BootWorld(1_920, 1_080, settings: settings, body: (form, _) =>
        {
            MoveAllPanels(form);
            ResizeByLowerCorner(form, panel: form.UI.PlayerInfoWindow.MainWindow, byX: -700, byY: -400);
            moved = Places(form);
        });
        Rect[] saved = SavedPanels(settings);
        BootWorld(640, 480, settings: settings, body: (form, displayHost) =>
        {
            Window worldMap = form.UI.ScannerWindow.MainWindow, events = form.UI.PlayerInfoWindow.MainWindow;
            foreach (Window panel in (Window[])[worldMap, events])
            {
                Assert.True(panel.Visible);
                Assert.InRange(panel.WinLeft, low: 0, high: 640 - panel.WinWidth);
                Assert.InRange(panel.WinTop, low: 0, high: 480 - TaskBarHeight - panel.WinHeight);
            }

            ResizeWindow(form, displayHost, 1_920, 1_080);
            Assert.Equal(moved, actual: Places(form));
            ResizeWindow(form, displayHost, 640, 480);

            // A move on this image is the choice of the player from now on.
            Drag(form, panel: worldMap, byX: -30, byY: 10);
            WindowPlace place = WindowPlace.Of(worldMap);
            ResizeWindow(form, displayHost, 1_920, 1_080);
            Assert.Equal(place, actual: WindowPlace.Of(worldMap));
        });
        Assert.NotEqual(saved[0], SavedPanels(settings)[0]);
        Assert.Equal(saved[1..], SavedPanels(settings)[1..]);
    }

    // The title has another size in full screen than the game, so each start resets the layout for both.
    [InstalledFact]
    public void AStartInFullScreenBringsThePanelsBack()
    {
        MemorySettingsStore settings = new();
        string[] moved = [];
        for (int i = 0; i < 3; i++)
        {
            TitleSceneSizeTests.Boot(
                fullscreen: true, allowSwitches: true, displayWidth: 1_024, displayHeight: 768, desktopWidth: 1_920, desktopHeight: 1_080,
                windowWidth: 1_024, windowHeight: 768, loadSave: true, settings: settings, body: (form, displayHost) =>
                {
                    for (int frame = 0; frame < 60 && form.UI.Engine.StrategicMapOrNull is null; frame++)
                    {
                        TitleSceneSizeTests.Step(form);
                    }

                    form.UI.NewTurnDialog.Window.Visible = false;
                    TitleSceneSizeTests.Step(form);
                    TitleSceneSizeTests.Step(form);
                    Assert.Equal((1_024, 768), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
                    if (moved.Length == 0)
                    {
                        _ = MoveEventsAndMinimizeWorldMap(form);
                        moved = Places(form);
                    }

                    Assert.Equal(moved, actual: Places(form));
                    Assert.Equal((true, false), (form.UI.PlayerInfoWindow.MainWindow.Visible, form.UI.ScannerWindow.MainWindow.Visible));
                });
        }
    }

    [InstalledFact]
    public void AClosedPanelStaysClosedAtTheNextStart()
    {
        MemorySettingsStore settings = new();
        BootWorld(640, 480, settings: settings, body: static (form, _) =>
        {
            Press(form, control: Child(form.UI.ScannerWindow.MainWindow, name: "SMinIcon"));
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "InfoBtn"));
            StartBattle(form);
            Press(form, control: Child(form.UI.CombatScanner.CombatScannerWindow, name: "SMinIcon"));
            EventWindowBattle670Tests.EndBattle(form, report: new());
            AssertClosed(form, isClosed: true);
        });
        BootWorld(734, 372, settings: settings, body: static (form, displayHost) =>
        {
            // The stack shows every panel. The full image shows the ones of the player.
            AssertStack(form, panels: [form.UI.ScannerWindow.MainWindow, form.UI.PlayerInfoWindow.MainWindow], openPanel: 0, width: WorldWidth);
            ResizeWindow(form, displayHost, 640, 480);
            AssertClosed(form, isClosed: true);
        });
        BootWorld(640, 480, settings: settings, body: static (form, _) =>
        {
            AssertClosed(form, isClosed: true);
            StartBattle(form);
            Assert.False(form.UI.CombatScanner.CombatScannerWindow.Visible);
            Press(form, control: form.UI.TaskBar.CombatScannerButton);
            Assert.True(form.UI.CombatScanner.CombatScannerWindow.Visible);
            EventWindowBattle670Tests.EndBattle(form, report: new());
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "WMButton"));
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "InfoBtn"));
            AssertClosed(form, isClosed: false);
        });
        BootWorld(640, 480, settings: settings, body: static (form, _) =>
        {
            AssertClosed(form, isClosed: false);
            StartBattle(form);
            Assert.True(form.UI.CombatScanner.CombatScannerWindow.Visible);
        });

        static void AssertClosed(MainForm form, bool isClosed)
            => Assert.Equal((!isClosed, !isClosed), (form.UI.ScannerWindow.MainWindow.Visible, form.UI.PlayerInfoWindow.MainWindow.Visible));
    }

    [InstalledFact]
    public void AResetOfThePlayerIsStillThereAtTheNextStart()
    {
        MemorySettingsStore settings = new();
        string[] first = [];
        BootWorld(1_024, 768, settings: settings, body: (form, _) =>
        {
            first = Places(form);
            MoveAllPanels(form);
            Press(form, control: Child(form.UI.ScannerWindow.MainWindow, name: "SMinIcon"));
            Menu settingsMenu = new(null) { SelectedItem = 3 };
            form.UI.PopupWindows.SettingsMenuSelect(settingsMenu);
            TitleSceneSizeTests.Step(form);
            Assert.Equal(first, actual: Places(form));
            Assert.True(form.UI.ScannerWindow.MainWindow.Visible);
        });
        Assert.All(SavedPanels(settings), action: static place => Assert.Equal(default, place));
        BootWorld(1_024, 768, settings: settings, body: (form, _) =>
        {
            Assert.Equal(first, actual: Places(form));
            Assert.True(form.UI.ScannerWindow.MainWindow.Visible);
        });
    }

    // An older version saved the first layout of its image for every panel that the player left alone.
    [InstalledFact]
    public void TheFirstLayoutOfAnOlderVersionIsNoChoiceOfThePlayer()
    {
        // The values of an older version at 480, 372, 768 and 1080 rows.
        string[][] olderPlaces =
        [
            ["0,0,200,216", "0,216,200,216", "0,216,200,216", "0,0,200,216", "0,0,150,170", "0,0,150,262"],
            ["0,0,200,216", "0,162,200,216", "0,162,200,216", "0,0,200,216", "0,0,150,170", "0,0,150,262"],
            ["0,0,222,240", "0,240,222,240", "0,240,222,240", "0,0,222,240", "0,0,249,283", "0,0,249,437"],
            ["0,0,318,344", "0,344,318,344", "0,344,318,344", "0,0,318,344", "0,0,358,406", "0,0,358,626"],
        ];
        string[] first = [];
        BootWorld(800, 600, body: (form, _) => first = Places(form));
        foreach (string[] places in olderPlaces)
        {
            AssertStart(places);

            // The Events panel is a choice of the player, and so is a World Map that looks like the first layout of another image.
            AssertStart([.. places[..3], "60,10,230,250", .. places[4..]], movedPanel: 3, movedPlace: new(60, 10, 230, 250));
            AssertStart(["0,0,301,326", .. places[1..]], movedPanel: 0, movedPlace: new(0, 0, 301, 326));
        }

        // A version between kept only the choices of the player.
        AssertStart(["0,0,222,240", "0,0,0,0", "0,0,0,0", "0,0,0,0", "0,0,0,0", "0,0,0,0"], movedPanel: 0, movedPlace: new(0, 0, 222, 240));

        void AssertStart(string[] places, int movedPanel = -1, Rect movedPlace = default)
        {
            MemorySettingsStore settings = new();
            for (int i = 0; i < places.Length; i++)
            {
                settings.Write($@"{SettingsKey}General\rectangles\{(int)s_panelSlots[i]}", value: places[i]);
            }

            BootWorld(800, 600, settings: settings, body: (form, _) =>
            {
                string[] present = Places(form);
                Window[] panels = Panels(form);
                for (int i = 0; i < panels.Length; i++)
                {
                    if (i == movedPanel)
                    {
                        WindowPlace place = WindowPlace.Of(panels[i]);
                        Assert.Equal(movedPlace, actual: place.AlignHeight == AlignHeight.Bottom ? place.FromBottom : place.FromTop);
                    }
                    else
                    {
                        Assert.Contains($"{panels[i].Name} {WindowPlace.Of(panels[i])}", collection: first);
                    }
                }
            });
            Rect[] expected = new Rect[places.Length];
            if (movedPanel >= 0)
            {
                expected[movedPanel] = movedPlace;
            }

            Assert.Equal(expected, actual: SavedPanels(settings));
        }
    }

    // The other windows of the saved layout had the same fault.
    [InstalledFact]
    public void AStartBringsTheOtherMovedWindowsBack()
    {
        WindowLayoutSlot[] slots = [WindowLayoutSlot.Unit, WindowLayoutSlot.Realm, WindowLayoutSlot.Magic, WindowLayoutSlot.Chat];
        MemorySettingsStore settings = new();
        WindowPlace[] moved = [];
        BootWorld(1_024, 768, settings: settings, body: (form, _) =>
        {
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "OVButton"));
            Window realm = form.UI.RealmWindow.Window;
            Assert.True(realm.Visible);
            Drag(form, panel: realm, byX: 20, byY: -60);
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "OV2Btn"));
            Window magic = form.UI.MagicWindow.Window;
            Assert.True(magic.Visible);
            Drag(form, panel: magic, byX: 30, byY: -70);
            foreach (Window window in (Window[])[form.UI.UnitWindow.MainWindow, form.UI.ChatWindow.MainWindow])
            {
                window.Alignment.AlignWidth = AlignWidth.Left;
                window.Alignment.LeftOffset = 300;
                window.WinWidth = Math.Max(window.MinWidth, val2: 500);
            }

            form.UI.UnitWindow.MainWindow.Alignment.AlignHeight = AlignHeight.Top;
            form.UI.ChatWindow.MainWindow.Alignment.BottomOffset = 90;
            moved = OtherPlaces(form);
        });
        Rect[] saved = [.. slots.Select(slot => Saved(settings, slot))];
        Assert.DoesNotContain(default, collection: saved);
        foreach ((int width, int height) in ((int, int)[])[(1_024, 768), (734, 372), (640, 480), (1_024, 768)])
        {
            BootWorld(width, height, settings: settings, body: (form, displayHost) =>
            {
                if (width == 640)
                {
                    Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "OVButton"));
                    Window realm = form.UI.RealmWindow.Window;
                    Assert.InRange(realm.WinLeft, low: 0, high: 640 - realm.WinWidth);
                    Assert.InRange(realm.WinTop, low: 0, high: 480 - TaskBarHeight - realm.WinHeight);
                }

                if (width != 1_024)
                {
                    ResizeWindow(form, displayHost, 1_024, 768);
                }

                Assert.Equal(moved, actual: OtherPlaces(form));
            });
            Assert.Equal(saved, slots.Select(slot => Saved(settings, slot)));
        }

        static WindowPlace[] OtherPlaces(MainForm form)
            => [
                .. ((Window[])[form.UI.UnitWindow.MainWindow, form.UI.RealmWindow.Window, form.UI.MagicWindow.Window, form.UI.ChatWindow.MainWindow])
                    .Select(static window => WindowPlace.Of(window) with { RightOffset = window.Alignment.LeftOffset, BottomOffset = window.Alignment.AlignHeight == AlignHeight.Top ? 0 : window.Alignment.BottomOffset }),
            ];
    }

    private static Window[] Panels(MainForm form) => [
        form.UI.ScannerWindow.MainWindow, form.UI.ControlWindow.MainWindow, form.UI.InfoWindow.MainWindow, form.UI.PlayerInfoWindow.MainWindow,
        form.UI.CombatScanner.CombatScannerWindow, form.UI.CombatUnitInfo.MainWindow,
    ];

    private static Rect[] SavedPanels(MemorySettingsStore settings) => [.. s_panelSlots.Select(slot => Saved(settings, slot))];

    private static Rect Saved(MemorySettingsStore settings, WindowLayoutSlot slot)
    {
        int[] values = [.. ((string)settings.Read($@"{SettingsKey}General\rectangles\{(int)slot}")!).Split(',').Select(int.Parse)];
        return new(values[0], values[1], values[2], values[3]);
    }

    // The mouse moves every panel and changes the size of the events.
    private static void MoveAllPanels(MainForm form)
    {
        UIContext ui = form.UI;
        HexSpriteSelection selection = ui.Engine.StrategicMap.Selection;
        Drag(form, panel: ui.ScannerWindow.MainWindow, byX: -50, byY: 15);
        SelectArmy(form, army: SeatedArmy(form));
        Drag(form, panel: ui.ControlWindow.MainWindow, byX: -300, byY: 20);
        selection.UnselectLocation();
        selection.SelectLocationHexSprite(SeatedCity(form));
        TitleSceneSizeTests.Step(form);
        Drag(form, panel: ui.InfoWindow.MainWindow, byX: -310, byY: 30);
        selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        Drag(form, panel: ui.PlayerInfoWindow.MainWindow, byX: -60, byY: -40);
        int height = ui.PlayerInfoWindow.MainWindow.WinHeight;
        ResizeByLowerCorner(form, panel: ui.PlayerInfoWindow.MainWindow, byX: 20, byY: 25);
        Assert.Equal(height + 25, actual: ui.PlayerInfoWindow.MainWindow.WinHeight);
        StartBattle(form);
        CombatMap map = ui.Engine.StrategicMap.CombatMap!;
        Drag(form, panel: ui.CombatScanner.CombatScannerWindow, byX: -45, byY: 12);
        map.Selection.UnselectLocation();
        map.Selection.SelectLocationHexSprite(BattleRules683Tests.Units(map)[0].UnitHexSprite);
        TitleSceneSizeTests.Step(form);
        Drag(form, panel: ui.CombatUnitInfo.MainWindow, byX: -200, byY: -10);
        EventWindowBattle670Tests.EndBattle(form, report: new());
        Assert.All(Panels(form), action: static panel => Assert.NotEqual(0, panel.Alignment.RightOffset));
    }

    private static void ResizeByLowerCorner(MainForm form, Window panel, int byX, int byY)
    {
        (int x, int y) = (panel.WinLeft + panel.WinWidth - 2, panel.WinTop + panel.WinHeight - 2);
        form.MouseDown(MouseButton.Left, shift: default, x: x, y: y);
        form.MouseMove(shift: default, x: x + byX, y: y + byY);
        form.MouseUp(MouseButton.Left, shift: default, x: x + byX, y: y + byY);
        TitleSceneSizeTests.Step(form);
    }
}

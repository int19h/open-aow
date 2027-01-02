using Aow.Game.Combat;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

// Issue 792. The windows come back to the places of the player at the next start. A second boot with the settings of the
// first one is a restart.
public sealed class SidePanelRestartTests : SidePanelTestBase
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
                    Assert.Equal((1_920, 1_080), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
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
            EventWindowBattleTestBase.EndBattle(form, report: new());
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
            EventWindowBattleTestBase.EndBattle(form, report: new());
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

    // Issue 824. The layout of an upright iPad Pro gives the Party panel 409 by 442 pixels, and the window cuts that to its
    // largest size itself. Found on the way back: the panel kept this size over the map, also after a restart.
    [InstalledFact]
    public void ACutOfTheProgramIsNoChoiceOfThePlayer()
    {
        foreach ((int cutWidth, int cutHeight) in ((int, int)[])[(1_032, 1_376), (2_400, 2_000)])
        {
            MemorySettingsStore settings = new();
            string[] landscape = [], upright = [];
            BootWorld(1_376, 1_032, settings: settings, body: (form, displayHost) =>
            {
                ShowEveryWindow(form);
                landscape = Places(form);
                ResizeWindow(form, displayHost, cutWidth, cutHeight);
                ShowEveryWindow(form);
                upright = Places(form);
                Window party = form.UI.ControlWindow.MainWindow;
                Assert.Equal((party.MaxWidth, party.MaxHeight), (party.WinWidth, party.WinHeight));
                ResizeWindow(form, displayHost, 1_376, 1_032);
                ShowEveryWindow(form);
                Assert.Equal(landscape, actual: Places(form));
                ResizeWindow(form, displayHost, cutWidth, cutHeight);
                ShowEveryWindow(form);
                Assert.Equal(upright, actual: Places(form));
            });
            AssertNothingIsSaved();
            BootWorld(1_376, 1_032, settings: settings, body: (form, _) =>
            {
                ShowEveryWindow(form);
                Assert.Equal(landscape, actual: Places(form));
            });
            AssertNothingIsSaved();

            void AssertNothingIsSaved()
            {
                WindowLayoutSlot[] slots = [.. s_panelSlots, WindowLayoutSlot.Unit, WindowLayoutSlot.Realm, WindowLayoutSlot.Magic, WindowLayoutSlot.Chat];
                Assert.All(slots, action: slot => Assert.Equal(default, Saved(settings, slot)));
            }
        }
    }

    [InstalledFact]
    public void OnlyAMovementOfThePlayerIsAChoice()
    {
        MemorySettingsStore settings = new();
        WindowPlace moved = default;
        BootWorld(1_032, 1_376, settings: settings, body: (form, displayHost) =>
        {
            SelectArmy(form, army: SeatedArmy(form));
            Window party = form.UI.ControlWindow.MainWindow;
            WindowPlace first = WindowPlace.Of(party);

            // A press that stays on its pixel, and a way there and back.
            Drag(form, panel: party, byX: 0, byY: 0);
            Assert.Null(form.UI.General.WorldPanels.Find(party)!.PlayerPlace);
            Drag(form, panel: party, byX: -70, byY: 25);
            moved = WindowPlace.Of(party);
            Assert.Equal(first with { RightOffset = 70, TopOffset = first.TopOffset + 25 }, moved);
            Assert.Equal(moved, form.UI.General.WorldPanels.Find(party)!.PlayerPlace);
            Drag(form, panel: party, byX: 70, byY: -25);
            Assert.Null(form.UI.General.WorldPanels.Find(party)!.PlayerPlace);

            // The place of the player is there after every size.
            Drag(form, panel: party, byX: -70, byY: 25);
            ResizeWindow(form, displayHost, 1_376, 700);
            Assert.NotEqual(moved, WindowPlace.Of(party));
            ResizeWindow(form, displayHost, 1_032, 1_376);
            Assert.Equal(moved, WindowPlace.Of(party));
        });
        Assert.Equal(moved.FromTop, Saved(settings, slot: WindowLayoutSlot.Control));
    }

    // A version without the mark for choices saved a panel with the cut, when it had been visible.
    [InstalledFact]
    public void ACutPanelOfAnOlderVersionIsNoChoiceOfThePlayer()
    {
        MemorySettingsStore settings = new();
        string[] places = ["0,0,409,442", "0,442,400,432", "0,442,409,442", "0,0,409,442", "60,10,230,250", "0,0,0,0"];
        for (int i = 0; i < places.Length; i++)
        {
            settings.Write($@"{SettingsKey}General\rectangles\{(int)s_panelSlots[i]}", value: places[i]);
        }

        BootWorld(1_376, 1_032, settings: settings, body: static (_, _) => { });
        Assert.Equal([default, default, default, default, new Rect(60, 10, 230, 250), default], SavedPanels(settings));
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
                window.WinLeft = 300;
                window.WinTop = 40;
                window.WinWidth = Math.Max(window.MinWidth, val2: 500);

                // The window tells in this way that the player moved it.
                window.RaiseChange();
                window.RaisePlacedByPlayer();
            }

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

    // A phone has only a small image, so what the player does with these windows there counts. The game moves them too, to
    // fit them into the image, and that is no choice.
    [InstalledFact]
    public void AMoveOfAFreeWindowOnASmallImageCounts()
    {
        foreach (WindowLayoutSlot slot in (WindowLayoutSlot[])[WindowLayoutSlot.Realm, WindowLayoutSlot.Magic, WindowLayoutSlot.Chat])
        {
            MemorySettingsStore settings = new();
            WindowPlace onFullImage = default, onSmallImage = default;
            Rect saved = default;
            BootWorld(1_024, 768, settings: settings, body: (form, displayHost) =>
            {
                Window window = Open(form, slot);
                Drag(form, panel: window, byX: 300, byY: -90);
                ResizeByLowerCorner(form, panel: window, byX: 50, byY: 40);
                onFullImage = Place(window);
                form.UI.General.SaveLayout();
                saved = Saved(settings, slot);

                // The window does not fit, so the game moves it. The full image gives the place of the player back.
                ResizeWindow(form, displayHost, 734, 372);
                window = Open(form, slot);
                AssertOnImage(window, imageWidth: 734, imageHeight: 372);
                Assert.NotEqual(onFullImage, actual: Place(window));
                form.UI.General.SaveLayout();
                Assert.Equal(saved, actual: Saved(settings, slot));
                ResizeWindow(form, displayHost, 1_024, 768);
                Assert.Equal(onFullImage, actual: Place(window));
            });
            Assert.Equal(saved, actual: Saved(settings, slot));
            BootWorld(734, 372, settings: settings, body: (form, displayHost) =>
            {
                Window window = Open(form, slot);
                Drag(form, panel: window, byX: -40, byY: window.WinTop > 40 ? -20 : 20);
                ResizeByLowerCorner(form, panel: window, byX: -30, byY: -25);
                onSmallImage = Place(window);
                ResizeWindow(form, displayHost, 1_024, 768);
                Assert.Equal(onSmallImage, actual: Place(window));
                ResizeWindow(form, displayHost, 734, 372);
            });
            Assert.NotEqual(saved, actual: Saved(settings, slot));

            // Another start on the small image, and then one on the full image.
            foreach ((int width, int height) in ((int, int)[])[(734, 372), (1_024, 768)])
            {
                BootWorld(width, height, settings: settings, body: (form, _) =>
                {
                    Window window = Open(form, slot);
                    Assert.Equal(onSmallImage, actual: Place(window));
                    AssertOnImage(window, imageWidth: width, imageHeight: height);
                });
            }
        }

        static Window Open(MainForm form, WindowLayoutSlot slot)
        {
            (Window window, string button) = slot is WindowLayoutSlot.Realm
                ? (form.UI.RealmWindow.Window, "OVButton")
                : slot is WindowLayoutSlot.Magic ? (form.UI.MagicWindow.Window, "OV2Btn") : (form.UI.ChatWindow.MainWindow, "");
            if (slot is WindowLayoutSlot.Chat)
            {
                // Only a game with several players has the button of the chat.
                window.Visible = true;
                TitleSceneSizeTests.Step(form);
            }
            else if (!window.Visible)
            {
                Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: button));
            }

            Assert.True(window.Visible);
            return window;
        }

        static WindowPlace Place(Window window)
            => WindowPlace.Of(window) with { RightOffset = window.Alignment.LeftOffset, BottomOffset = window.Alignment.AlignHeight == AlignHeight.Top ? 0 : window.Alignment.BottomOffset, TopOffset = window.Alignment.AlignHeight == AlignHeight.Top ? window.Alignment.TopOffset : 0 };

        static void AssertOnImage(Window window, int imageWidth, int imageHeight)
        {
            Assert.InRange(window.WinLeft, low: 0, high: imageWidth - window.WinWidth);
            Assert.InRange(window.WinTop, low: 0, high: imageHeight - TaskBarHeight - window.WinHeight);
        }
    }

    [InstalledFact]
    public void ATitleBarInTheStackOpensAClosedPanelForGood()
    {
        MemorySettingsStore settings = new();
        BootWorld(640, 480, settings: settings, body: static (form, displayHost) =>
        {
            Window worldMap = form.UI.ScannerWindow.MainWindow, events = form.UI.PlayerInfoWindow.MainWindow;
            Press(form, control: Child(worldMap, name: "SMinIcon"));
            Press(form, control: Child(form.UI.TaskBar.TaskWindow, name: "InfoBtn"));

            // The stack always has an open panel. That one alone is no wish of the player.
            ResizeWindow(form, displayHost, 734, 372);
            AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);
            ResizeWindow(form, displayHost, 640, 480);
            Assert.Equal((false, false), (worldMap.Visible, events.Visible));
            ResizeWindow(form, displayHost, 734, 372);
            PressBar(form, panel: events);
            AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
            ResizeWindow(form, displayHost, 640, 480);
            Assert.Equal((false, true), (worldMap.Visible, events.Visible));
            ResizeWindow(form, displayHost, 734, 372);
        });
        BootWorld(734, 372, settings: settings, body: static (form, _) =>
        {
            Window worldMap = form.UI.ScannerWindow.MainWindow;

            // Events is the one that the player left open.
            AssertStack(form, panels: [worldMap, form.UI.PlayerInfoWindow.MainWindow], openPanel: 1, width: WorldWidth);
            PressBar(form, panel: worldMap);
        });
        BootWorld(640, 480, settings: settings, body: static (form, _) =>
        {
            Assert.Equal((true, true), (form.UI.ScannerWindow.MainWindow.Visible, form.UI.PlayerInfoWindow.MainWindow.Visible));
            StartBattle(form);
            Press(form, control: Child(form.UI.CombatScanner.CombatScannerWindow, name: "SMinIcon"));
        });
        BootWorld(734, 372, settings: settings, body: static (form, displayHost) =>
        {
            StartBattle(form);
            Window battleMap = form.UI.CombatScanner.CombatScannerWindow, unit = form.UI.CombatUnitInfo.MainWindow;
            CombatMap map = form.UI.Engine.StrategicMap.CombatMap!;
            map.Selection.UnselectLocation();
            map.Selection.SelectLocationHexSprite(BattleRules683Tests.Units(map)[0].UnitHexSprite);
            TitleSceneSizeTests.Step(form);
            Assert.NotEqual(0, battleMap.CutRows);
            Assert.Equal(0, unit.CutRows);
            PressBar(form, panel: battleMap);
            Assert.Equal(0, battleMap.CutRows);
            ResizeWindow(form, displayHost, 640, 480);
            Assert.True(battleMap.Visible);
        });
    }

    private static Window[] Panels(MainForm form) => [
        form.UI.ScannerWindow.MainWindow, form.UI.ControlWindow.MainWindow, form.UI.InfoWindow.MainWindow, form.UI.PlayerInfoWindow.MainWindow,
        form.UI.CombatScanner.CombatScannerWindow, form.UI.CombatUnitInfo.MainWindow,
    ];

    // Only a visible window takes its largest size.
    private static void ShowEveryWindow(MainForm form)
    {
        UIContext ui = form.UI;
        Window[] windows = [.. Panels(form), ui.UnitWindow.MainWindow, ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow];
        bool[] visible = [.. windows.Select(static window => window.Visible)];
        foreach (Window window in windows)
        {
            window.Visible = true;
            window.Setup();
        }

        TitleSceneSizeTests.Step(form);
        for (int i = 0; i < windows.Length; i++)
        {
            windows[i].Visible = visible[i];
        }

        TitleSceneSizeTests.Step(form);
    }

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
        EventWindowBattleTestBase.EndBattle(form, report: new());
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

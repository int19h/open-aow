using System.Text;
using System.Text.RegularExpressions;
using Aow.Formats;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. On an image lower than 480 rows the side panels are a stack of title bars with one open panel.</summary>
public sealed class SidePanelStackTests : SidePanelTestBase
{
    [InstalledFact]
    public void TheWorldPanelsAreAStackWithOneOpenPanel() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        ArmyHexSprite army = SeatedArmy(form);
        SelectArmy(form, army);
        Window[] panels = [ui.ScannerWindow.MainWindow, ui.ControlWindow.MainWindow, ui.PlayerInfoWindow.MainWindow];
        string[] full = FullLayout();
        WindowLayoutCheck.Draw(form, pictureName: "world-party");
        string[] fullFaults = [.. panels.SelectMany(panel => Faults(form, panel))];
        Assert.True(ui.TaskBar.PartyButton.Visible);

        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            for (int i = 0; i < panels.Length; i++)
            {
                PressBar(form, panel: panels[i]);
                AssertStack(form, panels: panels, openPanel: i, width: WorldWidth);
                CheckStack(form, panels: panels, openPanel: i, pictureName: $"world-party-open{i}", fullFaults);

                // The open panel has nothing to open or to close.
                PressBar(form, panel: panels[i]);
                AssertStack(form, panels: panels, openPanel: i, width: WorldWidth);
            }

            AssertTaskBar(form);
            AssertMapIsBesideTheStack(form, width: WorldWidth);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        // The shield of the player whose turn it is moves all the time.
        WindowLayoutCheck.AssertSameLayout(full, actual: FullLayout(), "/CurP CurrentImage=");

        // The bar of the battle is hidden here and has not taken its size yet.
        string[] FullLayout()
            => [.. panels.SelectMany(WindowLayoutCheck.Layout), .. WindowLayoutCheck.Layout(ui.TaskBar.TaskWindow).Where(static line => !line.Contains("/TBCombat/", comparisonType: StringComparison.Ordinal))];
    });

    [InstalledFact]
    public void ASelectionOpensItsPanelAndItsEndReturnsToTheOneBefore() => BootWorld(734, 372, body: static form =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, structure = ui.InfoWindow.MainWindow;
        Window events = ui.PlayerInfoWindow.MainWindow;
        map.Selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);
        CheckStack(form, panels: [worldMap, events], openPanel: 0, pictureName: "world-nothing-selected", fullFaults: []);

        PressBar(form, panel: events);
        AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
        CheckStack(form, panels: [worldMap, events], openPanel: 1, pictureName: "world-events", fullFaults: []);
        ArmyHexSprite army = SeatedArmy(form);
        SelectArmy(form, army);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

        // The map selects in its update too, and the frame that follows shows the panels at their places.
        map.Selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        ui.MapWindow.MainWindow.Updated += SelectOnce;
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

        // Another selection in the same moment keeps the panel from before.
        map.Selection.UnselectLocation();
        City city = SeatedCity(form);
        map.Selection.SelectLocationHexSprite(city);
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, structure, events], openPanel: 1, width: WorldWidth);
        WindowLayoutCheck.Resize(form, 640, 480);
        // On a full image this panel lies over the structure, because the player has a large image to move them apart.
        events.Visible = false;
        string[] fullFaults = Faults(form, panel: structure);
        WindowLayoutCheck.Resize(form, 734, 372);
        AssertStack(form, panels: [worldMap, structure, events], openPanel: 1, width: WorldWidth);
        CheckStack(form, panels: [worldMap, structure, events], openPanel: 1, pictureName: "world-structure", fullFaults);
        map.Selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        // The full image showed only the World Map without the structure.
        AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);

        // A change of the selected army does not take the player away from the panel that he opened.
        SelectArmy(form, army);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);
        PressBar(form, panel: worldMap);
        ui.MapEvents.TheMapArmyChanged(army.Army);
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 0, width: WorldWidth);

        // The windows that the game hides for the story come back as they were.
        ui.General.HideWindows();
        TitleSceneSizeTests.Step(form);
        Assert.False(worldMap.Visible || party.Visible || events.Visible);
        ui.General.ShowWindows();
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 0, width: WorldWidth);

        void SelectOnce(object? sender, EventArgs e)
        {
            ui.MapWindow.MainWindow.Updated -= SelectOnce;
            map.Selection.SelectLocationHexSprite(army);
        }
    });

    [InstalledFact]
    public void TheTargetSelectorTakesThePlaceOfThePartyWhileThePlayerAims() => BootWorld(734, 372, body: static form =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        Window target = ui.TargetSelectionDialog.Window;
        SelectArmy(form, army: SeatedArmy(form));
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            PressBar(form, panel: events);
            StartAiming(form);
            AssertPlace(form, panel: target, top: BarHeight, height: OpenHeight(form, panelCount: 3), width: WorldWidth);
            AssertPlace(form, panel: worldMap, top: 0, height: BarHeight, width: WorldWidth);
            WindowLayoutCheck.Draw(form, pictureName: "world-aiming");
            // The middle of the memo, which has no text, is under its label on the lowest image.
            string[] covered = height == 320 ? ["TargetSelectionDialog/Dlg/DefaultPnl/DefaultMemo"] : [];
            Assert.Equal(covered, WindowLayoutCheck.Faults(form, window: target).Select(static fault => fault[..fault.IndexOf(' ', comparisonType: StringComparison.Ordinal)]));

            // The world map answers during the aiming, because a target can be anywhere.
            PressBar(form, panel: worldMap);
            AssertPlace(form, panel: target, top: OpenHeight(form, panelCount: 3), height: BarHeight, width: WorldWidth);
            PressBar(form, panel: target);
            Press(form, control: ui.TargetSelectionDialog.MainButton);
            TitleSceneSizeTests.Step(form);
            Assert.False(target.Visible);
            AssertStack(form, panels: [worldMap, party, events], openPanel: 2, width: WorldWidth);
        }

        // The end of the selection during the aiming ends both.
        StartAiming(form);
        ui.Engine.StrategicMap.Selection.UnselectLocation();
        ui.Engine.StrategicMap.TargetSelection.Deactivate();
        ui.Engine.StrategicMap.Selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
    });

    [InstalledFact]
    public void TheBattlePanelsAreAStackToo() => BootWorld(734, 372, body: static form =>
    {
        UIContext ui = form.UI;
        Window battleMap = ui.CombatScanner.CombatScannerWindow, unit = ui.CombatUnitInfo.MainWindow;
        Window[] panels = [battleMap, unit];
        StartBattle(form);
        CombatMap map = ui.Engine.StrategicMap.CombatMap!;
        map.Selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [battleMap], openPanel: 0, width: BattleWidth);
        CheckStack(form, panels: [battleMap], openPanel: 0, pictureName: "battle-nothing-selected", fullFaults: []);
        TacticalBattleUnit battleUnit = BattleRules683Tests.Units(map)[0];
        map.Selection.SelectLocationHexSprite(battleUnit.UnitHexSprite);
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: panels, openPanel: 1, width: BattleWidth);
        WindowLayoutCheck.Resize(form, 640, 480);
        WindowLayoutCheck.Draw(form, pictureName: "battle-unit");
        string[] fullFaults = [.. panels.SelectMany(panel => Faults(form, panel))];
        // The panel of the unit has its first full height at 327 rows (issue 788).
        foreach ((int width, int height) in (IEnumerable<(int Width, int Height)>)[.. WindowLayoutCheck.SmallImages, (640, 326), (640, 327)])
        {
            WindowLayoutCheck.Resize(form, width, height);
            for (int i = 0; i < panels.Length; i++)
            {
                PressBar(form, panel: panels[i]);
                AssertStack(form, panels: panels, openPanel: i, width: BattleWidth);
                // Nothing changes without a press.
                TitleSceneSizeTests.Step(form);
                AssertStack(form, panels: panels, openPanel: i, width: BattleWidth);
                CheckStack(form, panels: panels, openPanel: i, pictureName: $"battle-open{i}", fullFaults);
            }

            AssertTaskBar(form);
            AssertMapIsBesideTheStack(form, width: BattleWidth);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        Assert.True(ui.TaskBar.CombatUnitButton.Visible && ui.TaskBar.CombatScannerButton.Visible);
        Assert.Equal((170, 262), (battleMap.WinHeight, unit.WinHeight));
        WindowLayoutCheck.Resize(form, 734, 372);
        EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
        AssertStack(form, panels: [ui.ScannerWindow.MainWindow, ui.PlayerInfoWindow.MainWindow], openPanel: 0, width: WorldWidth);
    });

    [InstalledFact]
    public void ASmallImageOpensThePanelOfTheSelection() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        HexSpriteSelection selection = ui.Engine.StrategicMap.Selection;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, structure = ui.InfoWindow.MainWindow;
        Window events = ui.PlayerInfoWindow.MainWindow;
        ArmyHexSprite army = SeatedArmy(form);
        City city = SeatedCity(form);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            // Without a selection it is the first panel that the player sees on the full image.
            selection.UnselectLocation();
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
            Press(form, control: Child(worldMap, name: "SMinIcon"));
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
            Press(form, control: Child(ui.TaskBar.TaskWindow, name: "WMButton"));
            Assert.True(worldMap.Visible);

            SelectArmy(form, army);
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

            // The end of the selection goes to the panel that opens without one.
            selection.UnselectLocation();
            TitleSceneSizeTests.Step(form);
            AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);

            // A desktop window that the player drags passes through many sizes. On each full one the game hides the party.
            WindowLayoutCheck.Resize(form, 800, 600);
            SelectArmy(form, army);
            WindowLayoutCheck.Resize(form, 700, 500);
            Assert.False(party.Visible);
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

            // From one small image to another the player keeps the panel that he opened.
            PressBar(form, panel: events);
            WindowLayoutCheck.Resize(form, width + 20, height + 10);
            AssertStack(form, panels: [worldMap, party, events], openPanel: 2, width: WorldWidth);

            WindowLayoutCheck.Resize(form, 640, 480);
            selection.UnselectLocation();
            selection.SelectLocationHexSprite(city);
            TitleSceneSizeTests.Step(form);
            Assert.True(structure.Visible);
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, structure, events], openPanel: 1, width: WorldWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
        }
    });

    [InstalledFact]
    public void ASmallImageOpensTheTargetSelectorDuringTheAiming() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        Window target = ui.TargetSelectionDialog.Window;
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            SelectArmy(form, army: SeatedArmy(form));
            StartAiming(form);
            WindowLayoutCheck.Resize(form, width, height);
            AssertAiming();

            // The aiming goes on through a full image and back.
            PressBar(form, panel: worldMap);
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.True(target.Visible);
            WindowLayoutCheck.Resize(form, width, height);
            AssertAiming();

            // Its button works, and the panel of the selection comes back.
            Press(form, control: ui.TargetSelectionDialog.MainButton);
            TitleSceneSizeTests.Step(form);
            Assert.False(target.Visible);
            AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

            // An aiming that ended on the full image leaves nothing behind.
            WindowLayoutCheck.Resize(form, 640, 480);
            StartAiming(form);
            WindowLayoutCheck.Resize(form, width, height);
            WindowLayoutCheck.Resize(form, 640, 480);
            Press(form, control: ui.TargetSelectionDialog.MainButton);
            TitleSceneSizeTests.Step(form);
            ui.Engine.StrategicMap.Selection.UnselectLocation();
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
        }

        void AssertAiming()
        {
            int openHeight = OpenHeight(form, panelCount: 3);
            AssertPlace(form, panel: worldMap, top: 0, height: BarHeight, width: WorldWidth);
            AssertPlace(form, panel: target, top: BarHeight, height: openHeight, width: WorldWidth);
            AssertPlace(form, panel: events, top: BarHeight + openHeight, height: BarHeight, width: WorldWidth);
        }
    });

    [InstalledFact]
    public void ASmallImageOpensTheUnitOfABattle() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        Window battleMap = ui.CombatScanner.CombatScannerWindow, unit = ui.CombatUnitInfo.MainWindow;
        StartBattle(form);
        CombatMap map = ui.Engine.StrategicMap.CombatMap!;
        TacticalBattleUnitHexSprite sprite = BattleRules683Tests.Units(map)[0].UnitHexSprite;
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            map.Selection.UnselectLocation();
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [battleMap], openPanel: 0, width: BattleWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
            map.Selection.SelectLocationHexSprite(sprite);
            TitleSceneSizeTests.Step(form);
            Assert.True(unit.Visible);
            WindowLayoutCheck.Resize(form, 700, 500);
            Assert.False(unit.Visible);
            WindowLayoutCheck.Resize(form, width, height);
            AssertStack(form, panels: [battleMap, unit], openPanel: 1, width: BattleWidth);

            // The start of a battle hides the panel after a unit was selected, and the stack shows it again.
            PressBar(form, panel: battleMap);
            ui.General.StartBattlePanels();
            unit.Visible = false;
            TitleSceneSizeTests.Step(form);
            AssertStack(form, panels: [battleMap, unit], openPanel: 1, width: BattleWidth);
            map.Selection.UnselectLocation();
            TitleSceneSizeTests.Step(form);
            AssertStack(form, panels: [battleMap], openPanel: 0, width: BattleWidth);
            WindowLayoutCheck.Resize(form, 640, 480);
        }
    });

    [InstalledFact]
    public void TheWorldPanelsComeBackAfterABattle() => BootWorld(734, 372, body: static form =>
    {
        UIContext ui = form.UI;
        HexSpriteSelection selection = ui.Engine.StrategicMap.Selection;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        ArmyHexSprite army = SeatedArmy(form);

        // The start of a battle ends the selection, so the panel from before the party is open afterwards.
        selection.UnselectLocation();
        TitleSceneSizeTests.Step(form);
        PressBar(form, panel: events);
        SelectArmy(form, army);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);
        StartBattle(form);
        EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
        AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);

        // The image becomes small during the battle, while the panels of the world are hidden.
        WindowLayoutCheck.Resize(form, 640, 480);
        StartBattle(form);
        WindowLayoutCheck.Resize(form, 734, 372);
        EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
        AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);

        // The same with a selection that is there when the battle ends.
        WindowLayoutCheck.Resize(form, 640, 480);
        StartBattle(form);
        selection.SelectLocationHexSprite(army);
        WindowLayoutCheck.Resize(form, 734, 372);
        EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);
    });

    [InstalledFact]
    public void ALoadOnASmallImageOpensThePanelOfTheSelection() => BootWorld(734, 372, body: static form =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        string save = $"{ui.Engine.StartupDirectory}Save\\{TestData.PlayedSaveName}";
        SelectArmy(form, army: SeatedArmy(form));
        PressBar(form, panel: events);

        // A load that fails leaves the open panel of the running game.
        Assert.False(General.LoadGame(ui.General, name: $"{ui.Engine.StartupDirectory}Save\\missing.asg").Loaded);
        TitleSceneSizeTests.Step(form);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 2, width: WorldWidth);

        Load();
        StepTwice();
        AssertStack(form, panels: [worldMap, events], openPanel: 0, width: WorldWidth);

        // The map selects before the first frame.
        PressBar(form, panel: events);
        Load();
        ui.Engine.StrategicMap.Selection.SelectLocationHexSprite(SeatedArmy(form));
        StepTwice();
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);

        // The game takes its display mode, with a reset of the layout, after the first frame.
        void StepTwice()
        {
            TitleSceneSizeTests.Step(form);
            TitleSceneSizeTests.Step(form);
        }

        void Load()
        {
            Assert.True(General.LoadGame(ui.General, name: save).Loaded);
            General.StartGame(ui.General);
            ui.NewTurnDialog.Window.Visible = false;
        }
    });

    // Issue 784. The list got its place with another height than the one of the open panel, and the newest events were below its edge.
    [InstalledFact]
    public void TheEventsPanelShowsTheNewestEvent() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        ListBox list = ui.PlayerInfoWindow.EventList;
        string save = FileBoundary.WriteName($"{ui.Engine.StartupDirectory}Save\\many events.asg");
        AddEvents(count: 40);
        ui.Engine.SaveHsm(save, progress: null, profile: GameProfile.WorldMap);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            // The image becomes small.
            WindowLayoutCheck.Resize(form, 640, 480);
            AssertNewest();
            WindowLayoutCheck.Resize(form, width, height);
            AssertNewest();
            PressBar(form, panel: events);
            AssertNewest();

            // A load, with the panel open and with it closed.
            Load();
            AssertNewest();
            Load();
            PressBar(form, panel: events);
            AssertNewest();
            WindowLayoutCheck.Draw(form, pictureName: "world-events-newest");

            // The title bar of another panel takes a row of the list, and it comes back.
            SelectArmy(form, army: SeatedArmy(form));
            AssertNewest();
            PressBar(form, panel: events);
            AssertNewest();

            // A new event in the open panel, in the closed one, and the start of a turn.
            AddEvents(count: 1);
            AssertNewest();
            PressBar(form, panel: worldMap);
            AddEvents(count: 3);
            PressBar(form, panel: events);
            AssertNewest();
            _ = ScrollBack();
            ui.MapEvents.TheMapSeatedPlayerChanged((sbyte)PlayerIdExtensions.ToOriginal(ui.Engine.StrategicMap.SeatedPlayer));
            TitleSceneSizeTests.Step(form);
            AssertNewest();

            // What the player scrolled back stays there.
            int place = ScrollBack();
            PressBar(form, panel: worldMap);
            PressBar(form, panel: events);
            Assert.Equal(place, list.ListOffset);
            WindowLayoutCheck.Resize(form, width, height + 10);
            Assert.Equal(place, list.ListOffset);
            WindowLayoutCheck.Resize(form, width, height);
            Assert.Equal(place, list.ListOffset);
            ui.Engine.StrategicMap.Selection.UnselectLocation();
            TitleSceneSizeTests.Step(form);
            Assert.Equal(place, list.ListOffset);
            PressBar(form, panel: worldMap);
            ui.General.ResetLayout();
            TitleSceneSizeTests.Step(form);
            PressBar(form, panel: events);
            Assert.Equal(place, list.ListOffset);
            AddEvents(count: 1);
            AssertNewest();
        }

        // A full image keeps the first row and not the last one, as the original does.
        WindowLayoutCheck.Resize(form, 800, 600);
        AssertNewest();
        int first = list.ListOffset;
        WindowLayoutCheck.Resize(form, 640, 480);
        Assert.Equal(first, list.ListOffset);
        Assert.True(first + list.VisibleRows < list.Items.Count);

        void AssertNewest()
        {
            Assert.True(list.Items.Count > 40 && list.VisibleRows is > 3 and < 20, userMessage: $"{list.VisibleRows} of {list.Items.Count}");
            Assert.Equal((list.Items.Count - list.VisibleRows, list.Items.Count - list.VisibleRows), (list.ListOffset, list.VerticalScrollBar!.Position));
            Assert.True(list.VisibleRows * list.ItemHeight <= list.WinHeight);
        }

        int ScrollBack()
        {
            Assert.True(list.CheckMouseWheel(steps: 3, shift: default, list.AbsoluteLeft + 40, list.AbsoluteTop + 40));
            TitleSceneSizeTests.Step(form);
            Assert.True(list.ListOffset + list.VisibleRows < list.Items.Count);
            return list.ListOffset;
        }

        void AddEvents(int count)
        {
            StrategicMap map = ui.Engine.StrategicMap;
            map.SynchronizeBegin();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    NewDayEventLog log = new(null, holder: map) { Player = map.SeatedPlayer };
                    map.Players[map.SeatedPlayer].EventLogbook.AddEvent(log);
                }
            }
            finally
            {
                map.SynchronizeEnd();
            }

            TitleSceneSizeTests.Step(form);
        }

        void Load()
        {
            Assert.True(General.LoadGame(ui.General, name: save).Loaded);
            General.StartGame(ui.General);
            ui.NewTurnDialog.Window.Visible = false;
            for (int i = 0; i < 4; i++)
            {
                TitleSceneSizeTests.Step(form);
            }
        }
    });

    [InstalledFact]
    public void TheSmallMapsKeepTheirProportionsAndTheirPresses() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        AssertScanner(form, panel: ui.ScannerWindow.MainWindow, scanner: ui.ScannerWindow.Scanner, fullSize: (131, 152));
        WindowLayoutCheck.Resize(form, 640, 480);
        StartBattle(form);
        AssertScanner(form, panel: ui.CombatScanner.CombatScannerWindow, scanner: ui.CombatScanner.Scanner, fullSize: (136, 142));
    });

    [InstalledFact]
    public void AFullImageBringsMovedMinimizedAndClosedPanelsBack() => BootWorld(640, 480, body: static form =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, party = ui.ControlWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        ArmyHexSprite army = SeatedArmy(form);
        SelectArmy(form, army);
        Press(form, control: Child(party, name: "CWMinIcon"));
        Press(form, control: Child(worldMap, name: "SMinIcon"));
        Assert.False(party.Visible || worldMap.Visible);
        Assert.True(ui.TaskBar.PartyButton.Visible);
        Drag(form, panel: events, byX: -60, byY: -40);
        events.WinHeight += 24;
        TitleSceneSizeTests.Step(form);
        WindowPlace moved = WindowPlace.Of(events);
        Assert.Equal((60, 88), (moved.RightOffset, moved.BottomOffset));
        ui.General.SaveLayout();
        Rect[] saved = SavedPlaces(ui);

        WindowLayoutCheck.Resize(form, 734, 372);
        // The party is selected, so its panel opens although the player minimized it on the full image.
        AssertStack(form, panels: [worldMap, party, events], openPanel: 1, width: WorldWidth);
        PressBar(form, panel: events);
        Drag(form, panel: events, byX: -60, byY: 40);
        AssertStack(form, panels: [worldMap, party, events], openPanel: 2, width: WorldWidth);
        ui.General.SaveLayout();
        Assert.Equal(saved, SavedPlaces(ui));
        ui.General.HideWindows();
        ui.General.ShowWindows();

        WindowLayoutCheck.Resize(form, 640, 480);
        Assert.Equal(moved, WindowPlace.Of(events));
        Assert.True(events.Visible && events.Draggable && events.Resizable);
        Assert.False(party.Visible || worldMap.Visible);
        Assert.True(ui.TaskBar.PartyButton.Visible);
        Press(form, control: ui.TaskBar.PartyButton);
        Assert.True(party.Visible);

        // The first layout that the player asks for on a small image holds on the full one.
        WindowLayoutCheck.Resize(form, 734, 372);
        ui.General.ForgetPlacesOfPlayer();
        ui.General.ResetLayout();
        WindowLayoutCheck.Resize(form, 640, 480);
        Assert.Equal((0, 0, 216), (events.Alignment.RightOffset, events.Alignment.BottomOffset, events.WinHeight));
        Assert.True(worldMap.Visible && party.Visible && events.Visible);
    });
}

/// <summary>What the tests of the side panels share.</summary>
public abstract partial class SidePanelTestBase
{
    private protected const int TaskBarHeight = 48;
    private protected const int BarHeight = SidePanelStack.TitleBarHeight;
    private protected const int ScannerFrames = 40;

    // A place of the map has 32 pixels, and the map has a border of 6 places.
    private protected const int ScenePlace = 32, SceneBorder = 6, BattleSideBorder = 8;
    private protected const int WorldWidth = 200, BattleWidth = 150;

    private protected static void AssertScanner(MainForm form, Window panel, Scanner scanner, (int Width, int Height) fullSize)
    {
        Assert.Equal(fullSize, (scanner.WinWidth, scanner.WinHeight));
        AssertScannerPresses(form, scanner);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            Assert.True(panel.WinHeight > panel.MinHeight);
            Assert.Equal(fullSize, (scanner.WinWidth, scanner.WinHeight));
            AssertScannerPresses(form, scanner);

            // The paper above and below the map takes no press.
            (int, int) before = Scene(form);
            Press(form, x: scanner.AbsoluteLeft + 60, y: scanner.AbsoluteTop - 8);
            Press(form, x: scanner.AbsoluteLeft + 60, y: panel.WinTop + panel.WinHeight - 12);
            Assert.Equal(before, Scene(form));
        }
    }

    private protected static void AssertScannerPresses(MainForm form, Scanner scanner)
    {
        MapLevel level = scanner.Level;
        int columns = level.Width - (form.UI.Engine.StrategicMap.CombatMap is null ? 12 : 16);
        int rows = level.Height - 12;
        (int left, int top) = (scanner.AbsoluteLeft, scanner.AbsoluteTop);

        // The buttons for the levels of the world cover the last two rows of the map.
        int bottom = scanner.OwnerComponent!.Children.OfType<TabPanel>().Select(static tabs => tabs.AbsoluteTop).Append(top + scanner.WinHeight).Min() - 1;

        // The view stops at the edge of the map, so a corner is in the view and not in its middle.
        AssertInView(x: left, y: top, column: 0, row: 0);
        AssertInView(x: left + scanner.WinWidth - 1, y: top, column: columns - 1, row: 0);
        AssertInView(x: left, y: bottom, column: 0, row: rows - 1);
        AssertInView(x: left + scanner.WinWidth - 1, y: bottom, column: columns - 1, row: rows - 1);
        AssertMiddle(x: left + (scanner.WinWidth / 2), y: top + (scanner.WinHeight / 2), column: columns / 2, row: rows / 2);

        // The frame is drawn at these places. Its middle is the view that the map has already.
        AssertMiddle(x: left + (scanner.WinWidth / 2), y: top + (scanner.WinHeight / 2), column: columns / 2, row: rows / 2);
        SizedRectangle frame = scanner.BoxRectangle;
        AssertMiddle(x: left + frame.Left + (frame.Width / 2), y: top + frame.Top + (frame.Height / 2), column: scanner.TileBoxLeft + (scanner.TileBoxWidth / 2), row: scanner.TileBoxTop + (scanner.TileBoxHeight / 2));

        void AssertInView(int x, int y, int column, int row)
        {
            Press(form, x: x, y: y);
            Assert.InRange(column, scanner.TileBoxLeft - 1, scanner.TileBoxLeft + scanner.TileBoxWidth + 1);
            Assert.InRange(row, scanner.TileBoxTop - 1, scanner.TileBoxTop + scanner.TileBoxHeight + 1);
        }

        void AssertMiddle(int x, int y, int column, int row)
        {
            int halfWidth = scanner.TileBoxWidth / 2;
            int halfHeight = scanner.TileBoxHeight / 2;
            Press(form, x: x, y: y);
            (int sceneX, int sceneY) = Scene(form);
            Assert.InRange((sceneX / ScenePlace) - (form.UI.Engine.StrategicMap.CombatMap is null ? SceneBorder : BattleSideBorder) + halfWidth, column - 1, column + 1);
            Assert.InRange((sceneY / ScenePlace) - SceneBorder + halfHeight, row - 1, row + 1);
        }
    }

    private protected static (int X, int Y) Scene(MainForm form) => (form.UI.MapWindow.MapViewer.SceneX, form.UI.MapWindow.MapViewer.SceneY);

    private protected static Rect[] SavedPlaces(UIContext ui)
        => [
            .. new[] { WindowLayoutSlot.PlayerInfo, WindowLayoutSlot.Control, WindowLayoutSlot.Scanner, WindowLayoutSlot.Info, WindowLayoutSlot.CombatScanner, WindowLayoutSlot.CombatUnit }
                .Select(slot => ui.Engine.Registry.ReadRectangle((int)slot)),
        ];

    private protected static int OpenHeight(MainForm form, int panelCount)
        => form.UI.General.Manager.WinHeight - TaskBarHeight - ((panelCount - 1) * BarHeight);

    private protected static void AssertStack(MainForm form, Window[] panels, int openPanel, int width)
    {
        int openHeight = OpenHeight(form, panelCount: panels.Length);
        int top = 0;
        for (int i = 0; i < panels.Length; i++)
        {
            int height = i == openPanel ? openHeight : BarHeight;
            AssertPlace(form, panel: panels[i], top: top, height: height, width: width);
            top += height;
        }

        Assert.Equal(form.UI.General.Manager.WinHeight - TaskBarHeight, top);
        UIContext ui = form.UI;
        Window[] all =
        [
            ui.ScannerWindow.MainWindow, ui.ControlWindow.MainWindow, ui.InfoWindow.MainWindow, ui.TargetSelectionDialog.Window,
            ui.PlayerInfoWindow.MainWindow, ui.CombatScanner.CombatScannerWindow, ui.CombatUnitInfo.MainWindow,
        ];
        Assert.Equal(panels.Select(static panel => panel.Owner), all.Where(static panel => panel.Visible).Select(static panel => panel.Owner));
    }

    private protected static void AssertPlace(MainForm form, Window panel, int top, int height, int width)
    {
        Assert.True(panel.Visible, userMessage: panel.Owner?.GetType().Name);
        Assert.Equal((form.UI.General.Manager.WinWidth - width, top, width, height), (panel.WinLeft, panel.WinTop, panel.WinWidth, panel.WinHeight));
    }

    // What lies over what, without the place. The labels of a full panel lie over each other too.
    private protected static string[] Faults(MainForm form, Window panel)
        => [.. WindowLayoutCheck.Faults(form, window: panel).Select(static fault => Regex.Replace(fault, pattern: " at [-0-9,]+ to [-0-9,]+", replacement: ""))];

    // Every control of the open panel gets its press as on a full image, and in a closed one the buttons of the title bar do.
    private protected static void CheckStack(MainForm form, Window[] panels, int openPanel, string pictureName, string[] fullFaults)
    {
        // The small map appears in parts, one in each frame.
        for (int i = 0; i < ScannerFrames; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        string[] faults = [.. Faults(form, panel: panels[openPanel]).Except(fullFaults)];
        Assert.True(faults.Length == 0, userMessage: string.Join('\n', values: faults));
        WindowManager manager = form.UI.General.Manager;
        foreach (Window panel in panels)
        {
            foreach (UIComponent button in panel.Children.OfType<Button>().Where(button => button.Visible && button.WinTop < BarHeight))
            {
                Assert.True(button.WinTop + button.WinHeight <= BarHeight);
                Assert.Same(button, manager.WindowUnder(button.AbsoluteLeft + (button.WinWidth / 2), button.AbsoluteTop + (button.WinHeight / 2)) is { } top
                    ? WindowLayoutCheck.PressReceiver(top, x: button.AbsoluteLeft + (button.WinWidth / 2), y: button.AbsoluteTop + (button.WinHeight / 2))
                    : null);
                Assert.DoesNotContain(button.Name, collection: ["Close", "Min", "SMinIcon", "CWMinIcon"]);
            }
        }
    }

    private protected static void AssertTaskBar(MainForm form)
    {
        TaskBar bar = form.UI.TaskBar;
        Assert.False(bar.PartyButton.Visible || bar.StructureButton.Visible || bar.CombatUnitButton.Visible || bar.CombatScannerButton.Visible);
        Assert.False(Child(bar.TaskWindow, name: "WMButton").Visible || Child(bar.TaskWindow, name: "InfoBtn").Visible);
        Assert.Empty(WindowLayoutCheck.Faults(form, window: bar.TaskWindow));
    }

    // The map window ends where the stack starts, so what the map centers is never behind a panel.
    private protected static void AssertMapIsBesideTheStack(MainForm form, int width)
    {
        Window map = form.UI.MapWindow.MainWindow;
        Assert.Equal((0, form.UI.General.Manager.WinWidth - width), (map.WinLeft, map.WinLeft + map.WinWidth));
    }

    private protected static UIComponent Child(Window window, string name)
        => WindowLayoutCheck.Walk(window).Single(control => control.Name == name);

    private protected static void PressBar(MainForm form, Window panel)
        => Press(form, x: panel.WinLeft + 60, y: panel.WinTop + (BarHeight / 2));

    private protected static void Press(MainForm form, UIComponent control)
        => Press(form, x: control.AbsoluteLeft + (control.WinWidth / 2), y: control.AbsoluteTop + (control.WinHeight / 2));

    private protected static void Press(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: default, x: x, y: y);
        form.MouseUp(MouseButton.Left, shift: default, x: x, y: y);
        TitleSceneSizeTests.Step(form);
    }

    private protected static void Drag(MainForm form, Window panel, int byX, int byY)
    {
        (int x, int y) = (panel.WinLeft + 60, panel.WinTop + (BarHeight / 2));
        form.MouseDown(MouseButton.Left, shift: default, x: x, y: y);
        form.MouseMove(shift: default, x: x + byX, y: y + byY);
        form.MouseUp(MouseButton.Left, shift: default, x: x + byX, y: y + byY);
        TitleSceneSizeTests.Step(form);
    }

    private protected static ArmyHexSprite SeatedArmy(MainForm form)
        => Sprites(form).OfType<ArmyHexSprite>().First(army => army.Army.Player == form.UI.Engine.StrategicMap.SeatedPlayer && army.Army.Units.Count > 2);

    private protected static City SeatedCity(MainForm form)
        => form.UI.Engine.StrategicMap.Players[form.UI.Engine.StrategicMap.SeatedPlayer!.Value].Structures.OfType<City>().First(static city => city.Owner is not null);

    private protected static IEnumerable<HexSprite> Sprites(MainForm form)
    {
        MapLevel level = form.UI.Engine.StrategicMap.MapContainer[0];
        for (int y = 0; y < level.Height; y++)
        {
            for (int x = 0; x < level.Width; x++)
            {
                if (level.GetField(x, y).FindArmyHexSprite() is { } army)
                {
                    yield return army;
                }
            }
        }
    }

    private protected static void SelectArmy(MainForm form, ArmyHexSprite army)
    {
        HexSpriteSelection selection = form.UI.Engine.StrategicMap.Selection;
        selection.UnselectLocation();
        selection.SelectLocationHexSprite(army);
        TitleSceneSizeTests.Step(form);
        Assert.True(form.UI.ControlWindow.MainWindow.Visible);
    }

    private protected static void StartAiming(MainForm form)
    {
        TargetSelectionControl selection = form.UI.Engine.StrategicMap.TargetSelection;
        selection.Initialize(form);
        selection.TargetMode |= TargetSelectionModes.ExternalFloater;
        selection.Title = "Target";
        selection.CancelText = "Cancel";
        selection.Activate();
        TitleSceneSizeTests.Step(form);
        Assert.True(form.UI.TargetSelectionDialog.Window.Visible);
    }

    private protected static void StartBattle(MainForm form)
    {
        EventWindowBattle670Tests.StartBattle(form, report: new StringBuilder());
        // The turn button does this when its animation at the start of a turn ends.
        form.UI.General.Manager.OverlayPriority = 0;
        TitleSceneSizeTests.Step(form);
    }

    private protected static void BootWorld(int width, int height, Action<MainForm> body)
        => BootWorld(width, height, body: (form, _) => body(form));

    private protected static void BootWorld(int width, int height, Action<MainForm, HeadlessDisplayHost> body, MemorySettingsStore? settings = null)
        => WindowLayoutCheck.Boot(width, height, loadSave: true, settings: settings, body: (form, displayHost) =>
        {
            for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            body(form, displayHost);
        });
}

using System.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 776. The side panels have a minimum width, and the windows beside them keep free the width
/// that the panels really get. On an image lower than 480 rows they kept less, and the map ran under
/// the panels.
/// </summary>
public sealed class SidePanelWidth776Tests(ITestOutputHelper output)
{
    private const int WorldPanelMinimum = 200, BattlePanelMinimum = 150;

    // The frame of the map window, which takes no click for the map.
    private const int MapFrame = 12;

    private static readonly (int Width, int Height)[] s_lowImages = [(720, 360), (734, 372), (860, 465), (852, 393)];

    // The rectangles before the change (22d4d3875), measured with Describe.
    private static readonly (int Width, int Height, string World, string Battle)[] s_unchangedImages =
    [
        (640, 480, World: "0,0,440x272 0,272,440x160 0,272,440x160 0,272,440x160 440,0,200x216 440,216,200x216 440,216,200x216 440,216,200x216 440,216,200x216",
            Battle: "0,0,490x432 490,0,150x170 490,170,150x262"),
        (800, 600, World: "0,0,545x392 0,392,545x160 0,392,545x160 0,392,545x160 545,0,255x276 545,276,255x276 545,276,255x276 545,276,255x276 545,276,255x276",
            Battle: "0,0,609x552 609,0,191x217 609,217,191x335"),
        (1_024, 768, World: "0,0,802x560 0,560,802x160 0,560,802x160 0,560,802x160 802,0,222x240 802,480,222x240 802,240,222x240 802,240,222x240 802,480,222x240",
            Battle: "0,0,775x720 775,0,249x283 775,283,249x437"),
        (1_133, 744, World: "0,0,919x536 0,536,919x160 0,536,919x160 0,536,919x160 919,0,214x232 919,464,214x232 919,232,214x232 919,232,214x232 919,464,214x232",
            Battle: "0,0,893x696 893,0,240x273 893,273,240x423"),
    ];

    [InstalledFact]
    public void TheMapEndsWhereThePanelsStart() => Boot(width: 734, height: 372, body: form =>
    {
        foreach ((int width, int height) in s_lowImages)
        {
            Resize(form, width, height);
            _ = AssertWorld(form, panelWidth: WorldPanelMinimum);
        }

        foreach ((int width, int height, string world, _) in s_unchangedImages)
        {
            Resize(form, width, height);
            Assert.Equal(world, AssertWorld(form, panelWidth: null));
        }

        // The battle moves the map window to its battle place, and its end moves it back.
        Resize(form, 734, 372);
        StartBattle(form);
        _ = AssertBattle(form, panelWidth: BattlePanelMinimum);
        foreach ((int width, int height) in s_lowImages)
        {
            Resize(form, width, height);
            _ = AssertBattle(form, panelWidth: BattlePanelMinimum);
        }

        foreach ((int width, int height, _, string battle) in s_unchangedImages)
        {
            Resize(form, width, height);
            Assert.Equal(battle, AssertBattle(form, panelWidth: null));
        }

        Resize(form, 734, 372);
        EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
        _ = AssertWorld(form, panelWidth: WorldPanelMinimum);
    });

    [InstalledFact]
    public void AClickOnTheLastFreeColumnReachesTheMap() => Boot(width: 734, height: 372, body: static form =>
    {
        AssertClick(form, lastColumn: 734 - WorldPanelMinimum - MapFrame - 1);
        StartBattle(form);
        AssertClick(form, lastColumn: 734 - BattlePanelMinimum - MapFrame - 1);
    });

    private static void StartBattle(MainForm form)
    {
        EventWindowBattle670Tests.StartBattle(form, report: new StringBuilder());

        // The turn button does this when its animation at the start of a turn ends. Until then no click reaches the map.
        form.UI.General.Manager.OverlayPriority = 0;
        TitleSceneSizeTests.Step(form);
    }

    private static void AssertClick(MainForm form, int lastColumn)
    {
        const int row = 60;
        MapWindow mapWindow = form.UI.MapWindow;
        Assert.Equal(lastColumn, mapWindow.MainWindow.WinLeft + mapWindow.MainWindow.WinWidth - MapFrame - 1);
        StrategicMap map = form.UI.Engine.StrategicMap;
        HexSpriteMapMouse mouse = map.CombatMap?.Mouse ?? map.Mouse;
        form.MouseDown(MouseButton.Right, shift: default, x: 100, y: row);
        form.MouseUp(MouseButton.Right, shift: default, x: 100, y: row);
        Assert.NotEqual(lastColumn - MapFrame, mouse.X);
        form.MouseDown(MouseButton.Right, shift: default, x: lastColumn, y: row);
        Assert.Equal((lastColumn - MapFrame, row - MapFrame), (mouse.X, mouse.Y));
        form.MouseUp(MouseButton.Right, shift: default, x: lastColumn, y: row);
    }

    private string AssertWorld(MainForm form, int? panelWidth)
    {
        UIContext ui = form.UI;
        AssertColumns(form, panels: [ui.ScannerWindow.MainWindow, ui.PlayerInfoWindow.MainWindow]);
        foreach (Window window in WorldWindows(ui))
        {
            window.Visible = true;
        }

        TitleSceneSizeTests.Step(form);
        string places = Describe(WorldWindows(ui));
        output.WriteLine(places);
        AssertEdges(form, panelWidth, windows: [ui.MapWindow.MainWindow, ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow],
            panels: [ui.ScannerWindow.MainWindow, ui.PlayerInfoWindow.MainWindow, ui.ControlWindow.MainWindow, ui.InfoWindow.MainWindow, ui.TargetSelectionDialog.Window]);
        Assert.Equal(ui.MapWindow.MainWindow.WinWidth - (2 * MapFrame), ui.MapWindow.MapViewer.SceneWidth);
        foreach (Window window in new[] { ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow, ui.ControlWindow.MainWindow, ui.InfoWindow.MainWindow, ui.TargetSelectionDialog.Window })
        {
            window.Visible = false;
        }

        return places;
    }

    private string AssertBattle(MainForm form, int? panelWidth)
    {
        UIContext ui = form.UI;
        ui.CombatUnitInfo.MainWindow.Visible = true;
        TitleSceneSizeTests.Step(form);
        string places = Describe(BattleWindows(ui));
        output.WriteLine(places);
        Window[] panels = [ui.CombatScanner.CombatScannerWindow, ui.CombatUnitInfo.MainWindow];
        AssertColumns(form, panels);
        ui.ChatWindow.MainWindow.Visible = true;
        TitleSceneSizeTests.Step(form);
        AssertEdges(form, panelWidth, windows: [ui.MapWindow.MainWindow, ui.ChatWindow.MainWindow], panels);
        ui.ChatWindow.MainWindow.Visible = false;
        return places;
    }

    private static void AssertEdges(MainForm form, int? panelWidth, Window[] windows, Window[] panels)
    {
        int imageWidth = form.UI.General.Manager.WinWidth;
        int edge = panels[0].WinLeft;
        Assert.All(panels, action: panel => Assert.Equal((edge, imageWidth), (panel.WinLeft, panel.WinLeft + panel.WinWidth)));
        Assert.All(windows, action: window => Assert.Equal((0, edge), (window.WinLeft, window.WinLeft + window.WinWidth)));
        if (panelWidth is { } width)
        {
            Assert.Equal(width, imageWidth - edge);
        }
    }

    // The window that a click reaches, for each column at the height of each panel. On a low image the panels overlap each other.
    private static void AssertColumns(MainForm form, Window[] panels)
    {
        WindowManager manager = form.UI.General.Manager;
        Window map = form.UI.MapWindow.MainWindow;
        foreach (Window panel in panels)
        {
            int row = panel.WinTop + 20;
            for (int x = 0; x < manager.WinWidth; x++)
            {
                UIComponent? window = manager.WindowUnder(x, row);
                Assert.True(x < map.WinWidth ? ReferenceEquals(window, objB: map) : panels.Contains(window), userMessage: $"{manager.WinWidth}x{manager.WinHeight} column {x} row {row}: {window?.Name}, map width {map.WinWidth}");
            }
        }
    }

    internal static Window[] WorldWindows(UIContext ui)
        => [
            ui.MapWindow.MainWindow, ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow, ui.ScannerWindow.MainWindow,
            ui.PlayerInfoWindow.MainWindow, ui.ControlWindow.MainWindow, ui.InfoWindow.MainWindow, ui.TargetSelectionDialog.Window,
        ];

    internal static Window[] BattleWindows(UIContext ui) => [ui.MapWindow.MainWindow, ui.CombatScanner.CombatScannerWindow, ui.CombatUnitInfo.MainWindow];

    internal static string Describe(Window[] windows)
        => string.Join(' ', values: windows.Select(static window => $"{window.WinLeft},{window.WinTop},{window.WinWidth}x{window.WinHeight}"));

    internal static void Resize(MainForm form, int width, int height)
    {
        form.Display.ResizeBackSurfaces(width, height);
        TitleSceneSizeTests.Step(form);
        Assert.Equal((width, height), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
    }

    private static void Boot(int width, int height, Action<MainForm> body)
        => TitleSceneSizeTests.Boot(fullscreen: false, allowSwitches: false, displayWidth: 640, displayHeight: 480, desktopWidth: 1_920, desktopHeight: 1_080, windowWidth: width, windowHeight: height,
            body: (form, _) =>
            {
                for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
                {
                    TitleSceneSizeTests.Step(form);
                }

                form.UI.Engine.Hooks.SuppressAI = true;
                form.UI.NewTurnDialog.Window.Visible = false;
                TitleSceneSizeTests.Step(form);
                body(form);
            },
            loadSave: true,
            minimumImage: (320, 200));
}

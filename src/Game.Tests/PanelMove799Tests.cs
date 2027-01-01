using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 799. A panel that moves, changes its size or closes leaves the map whole at its old place.</summary>
// It starts whole games, so it stays out of the collection "Engine", whose tests share one small engine.
public sealed class PanelMove799Tests(ITestOutputHelper output) : SidePanelTestBase
{
    private static readonly (int Width, int Height)[] s_images = [(720, 360), (734, 372), (852, 393), (640, 480), (1_024, 768)];

    [InstalledFact]
    public void TheMapIsWholeWhereAPanelWas() => CheckEachImage(isBattle: false);

    [InstalledFact]
    public void TheBattleIsWholeWhereAPanelWas() => CheckEachImage(isBattle: true);

    /// <summary>
    /// The Realm, the Magic and the Chat window stand under the map, and it is smaller while one of them is open. The
    /// map gets these rows when the player moves the window away or changes its size. The original keeps them empty.
    /// </summary>
    [InstalledFact]
    public void TheMapTakesTheRowsOfAWindowThatThePlayerMoves()
    {
        foreach (bool emulate in (bool[])[false, true])
        {
            using EmulatedOriginalBugs emulation = new(isOn: emulate);
            foreach ((int width, int height) in s_images)
            {
                BootWorld(width, height, body: form =>
                {
                    Window map = form.UI.MapWindow.MainWindow;
                    int whole = height - TaskBarHeight, besideWindow = Math.Max(map.MinHeight, val2: whole - 160);
                    Window[] windows = [form.UI.RealmWindow.Window, form.UI.MagicWindow.Window, form.UI.ChatWindow.MainWindow];
                    foreach (Window window in windows)
                    {
                        foreach (bool isResized in (bool[])[false, true])
                        {
                            form.UI.General.ForgetPlacesOfPlayer();
                            form.UI.General.ResetLayout();
                            Open(form, window);
                            Assert.Equal(besideWindow, actual: map.WinHeight);

                            // With a second one open the map stays smaller until that one is free too.
                            Window other = windows[(Array.IndexOf(windows, value: window) + 1) % windows.Length];
                            Open(form, window: other);
                            Open(form, window);
                            MoveOrResize(form, window, isResized);
                            Assert.Equal(besideWindow, actual: map.WinHeight);
                            other.Visible = false;
                            TitleSceneSizeTests.Step(form);
                            Assert.Equal(whole, actual: map.WinHeight);
                            window.Visible = false;

                            form.UI.General.ForgetPlacesOfPlayer();
                            form.UI.General.ResetLayout();
                            Open(form, window);
                            MoveOrResize(form, window, isResized);
                            Assert.Equal(emulate ? besideWindow : whole, actual: map.WinHeight);
                            window.Visible = false;
                            TitleSceneSizeTests.Step(form);
                            Assert.Equal(emulate ? besideWindow : whole, actual: map.WinHeight);
                        }
                    }
                });
            }
        }

        static void Open(MainForm form, Window window)
        {
            window.Visible = false;
            window.Visible = true;
            TitleSceneSizeTests.Step(form);
        }

        static void MoveOrResize(MainForm form, Window window, bool isResized)
        {
            if (isResized)
            {
                // The upper edge, so the window gets larger.
                DragFrom(form, x: window.WinLeft + (window.WinWidth / 2), y: window.WinTop + 1, byX: 0, byY: -30);
            }
            else
            {
                Drag(form, panel: window, byX: 0, byY: -window.WinTop);
            }
        }
    }

    private static void DragFrom(MainForm form, int x, int y, int byX, int byY)
    {
        form.MouseDown(MouseButton.Left, shift: default, x, y);
        form.MouseMove(shift: default, x + byX, y + byY);
        form.MouseUp(MouseButton.Left, shift: default, x + byX, y + byY);
        TitleSceneSizeTests.Step(form);
    }

    // The small map draws itself in many frames.
    private static void Settle(MainForm form)
    {
        for (int i = 0; i < ScannerFrames; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private void CheckEachImage(bool isBattle)
    {
        List<string> faults = [];
        foreach ((int width, int height) in s_images)
        {
            BootWorld(width, height, body: form =>
            {
                List<string> faultsOfImage = [];
                if (isBattle)
                {
                    StartBattle(form);
                    // The turn button turns to the player who begins.
                    Settle(form);
                }
                else
                {
                    SelectArmy(form, army: SeatedArmy(form));
                }

                UIContext ui = form.UI;
                foreach (Window panel in isBattle
                    ? (Window[])[ui.CombatScanner.CombatScannerWindow, ui.CombatUnitInfo.MainWindow, ui.ChatWindow.MainWindow]
                    : [ui.ScannerWindow.MainWindow, ui.ControlWindow.MainWindow, ui.PlayerInfoWindow.MainWindow, ui.RealmWindow.Window, ui.MagicWindow.Window, ui.ChatWindow.MainWindow])
                {
                    MovePanel(form, panel, faults: faultsOfImage);
                }

                faults.AddRange(faultsOfImage.Select(fault => $"{width}x{height} {fault}"));
            });
        }

        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
    }

    private void MovePanel(MainForm form, Window panel, List<string> faults)
    {
        string name = panel.Owner!.GetType().Name;
        bool wasOpen = panel.Visible;
        panel.Visible = true;
        TitleSceneSizeTests.Step(form);
        WholeRedrawCheck.NoteFaults(form, place: $"{name}-open", faults);
        // In the stack of a small image a press on the title bar opens the panel, and the others get smaller.
        PressBar(form, panel);
        WholeRedrawCheck.NoteFaults(form, place: $"{name}-pressed", faults);
        string before = Place();
        Drag(form, panel, byX: -40, byY: -panel.WinTop);
        WholeRedrawCheck.NoteFaults(form, place: $"{name}-top", faults);
        Drag(form, panel, byX: 90, byY: 35);
        Drag(form, panel, byX: 25, byY: 50);
        WholeRedrawCheck.NoteFaults(form, place: $"{name}-down", faults);
        foreach (int change in (int[])[-30, 30])
        {
            DragFrom(form, x: panel.WinLeft + panel.WinWidth - 2, y: panel.WinTop + panel.WinHeight - 2, byX: change, byY: change);
            if (WindowLayoutCheck.Walk(panel).Any(static control => control is Scanner))
            {
                Settle(form);
            }

            WholeRedrawCheck.NoteFaults(form, place: $"{name}-size{change}", faults);
        }

        output.WriteLine($"{name} {before} then {Place()}");
        // The icon that minimizes or closes the panel, when this image has it.
        if (WindowLayoutCheck.Walk(panel).FirstOrDefault(static control => control is { Visible: true, Name: "SMinIcon" or "CWMinIcon" or "Minimize" or "Min" }) is { } icon)
        {
            Press(form, control: icon);
            Assert.False(panel.Visible);
            WholeRedrawCheck.NoteFaults(form, place: $"{name}-minimized", faults);
        }

        panel.Visible = true;
        TitleSceneSizeTests.Step(form);
        panel.Visible = false;
        TitleSceneSizeTests.Step(form);
        WholeRedrawCheck.NoteFaults(form, place: $"{name}-closed", faults);
        panel.Visible = wasOpen;
        TitleSceneSizeTests.Step(form);

        string Place() => $"{panel.WinLeft},{panel.WinTop} {panel.WinWidth}x{panel.WinHeight}";
    }
}

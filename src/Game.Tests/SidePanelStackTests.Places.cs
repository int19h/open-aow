using Aow.Game.Combat;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

// Issue 786. A change of the display resets the layout more than once, and the panels keep the places of the player.
// These tests change the image the way the program does: a resized window, Alt+Enter, the video dialog and a restart.
public sealed class SidePanelPlaceTests : SidePanelTestBase
{
    [InstalledFact]
    public void TheWayToFullScreenKeepsThePlacesOfThePlayer() => BootWorld(640, 480, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        WindowPlace moved = MoveEventsAndMinimizeWorldMap(form);
        for (int i = 0; i < 2; i++)
        {
            ResizeWindow(form, displayHost, 734, 372);
            AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
            SwapFullScreen(form, displayHost);
            AssertMoved(1_920, 1_080);
            SwapFullScreen(form, displayHost, windowWidth: 734, windowHeight: 372);
            AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);

            // The window gets a larger image without full screen.
            ResizeWindow(form, displayHost, 640, 480);
            AssertMoved(640, 480);
        }

        void AssertMoved(int expectedWidth, int expectedHeight)
        {
            Assert.Equal((expectedWidth, expectedHeight), (ui.General.Manager.WinWidth, ui.General.Manager.WinHeight));
            Assert.Equal((moved, true, false), (WindowPlace.Of(events), events.Visible, worldMap.Visible));
        }
    });

    [InstalledFact]
    public void TheVideoDialogKeepsThePlacesOfThePlayer() => BootWorld(640, 480, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        Window worldMap = ui.ScannerWindow.MainWindow, events = ui.PlayerInfoWindow.MainWindow;
        WindowPlace moved = MoveEventsAndMinimizeWorldMap(form);
        ResizeWindow(form, displayHost, 734, 372);
        ApplyVideoMode(form, isFullScreen: false);
        AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
        ApplyVideoMode(form, isFullScreen: true);
        Assert.True(displayHost.Fullscreen);
        Assert.Equal((moved, true, false), (WindowPlace.Of(events), events.Visible, worldMap.Visible));

        // The window that comes back is small.
        displayHost.ResizeImage(734, 372);
        ApplyVideoMode(form, isFullScreen: false);
        Assert.False(displayHost.Fullscreen);
        AssertStack(form, panels: [worldMap, events], openPanel: 1, width: WorldWidth);
        ApplyVideoMode(form, isFullScreen: true);
        Assert.Equal((moved, true, false), (WindowPlace.Of(events), events.Visible, worldMap.Visible));
    });

    [InstalledFact]
    public void TheWayToFullScreenKeepsThePlacesOfABattle() => BootWorld(640, 480, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        Window battleMap = ui.CombatScanner.CombatScannerWindow, unit = ui.CombatUnitInfo.MainWindow;
        StartBattle(form);
        CombatMap map = ui.Engine.StrategicMap.CombatMap!;
        map.Selection.UnselectLocation();
        map.Selection.SelectLocationHexSprite(BattleRules683Tests.Units(map)[0].UnitHexSprite);
        TitleSceneSizeTests.Step(form);
        Drag(form, panel: unit, byX: -40, byY: -30);
        Press(form, control: Child(battleMap, name: "SMinIcon"));
        WindowPlace moved = WindowPlace.Of(unit);
        Assert.Equal((40, false), (moved.RightOffset, battleMap.Visible));
        ResizeWindow(form, displayHost, 734, 372);
        AssertStack(form, panels: [battleMap, unit], openPanel: 1, width: BattleWidth);
        SwapFullScreen(form, displayHost);
        Assert.Equal((moved, true, false), (WindowPlace.Of(unit), unit.Visible, battleMap.Visible));
    });

    [InstalledFact]
    public void ARestartOnASmallImageKeepsThePlacesOfThePlayer()
    {
        MemorySettingsStore settings = new();
        WindowPlace moved = default;
        BootWorld(640, 480, settings: settings, body: (form, _) => moved = MoveEventsAndMinimizeWorldMap(form));

        // The first run on a small image never gets a full one, and it saves the settings too.
        BootWorld(734, 372, settings: settings, body: static (_, _) => { });
        foreach (bool isFullScreen in (ReadOnlySpan<bool>)[false, true])
        {
            BootWorld(734, 372, settings: settings, body: (form, displayHost) =>
            {
                if (isFullScreen)
                {
                    displayHost.DesktopSize = (1_920, 1_440);
                    displayHost.Scale = 3;
                    SwapFullScreen(form, displayHost);
                }
                else
                {
                    ResizeWindow(form, displayHost, 640, 480);
                }

                Assert.Equal(moved, actual: WindowPlace.Of(form.UI.PlayerInfoWindow.MainWindow));
                Assert.Equal(WindowPlace.Of(form.UI.ScannerWindow.MainWindow), actual: new(AlignHeight.Top, RightOffset: 0, TopOffset: 0, BottomOffset: 0, Width: 200, Height: 216));
            });
        }
    }

    // The registry gets no place that the player did not choose, so the first layout is the one of the new image.
    [InstalledFact]
    public void ARestartOnASmallImageGivesTheOtherPanelsThePlacesOfTheNewImage()
    {
        MemorySettingsStore settings = new();
        BootWorld(1_024, 768, settings: settings, body: static (form, _) => Assert.Equal(240, form.UI.ScannerWindow.MainWindow.WinHeight));
        BootWorld(734, 372, settings: settings, body: static (form, displayHost) =>
        {
            ResizeWindow(form, displayHost, 640, 480);
            string[] restarted = Places(form);
            ResizeWindow(form, displayHost, 734, 372);
            form.UI.General.ForgetPlacesOfPlayer();
            ResizeWindow(form, displayHost, 640, 480);
            Assert.Equal(Places(form), actual: restarted);
        });
    }
}

public abstract partial class SidePanelTestBase
{
    private protected static string[] Places(MainForm form)
        => [
            .. new[]
            {
                form.UI.ScannerWindow.MainWindow, form.UI.ControlWindow.MainWindow, form.UI.InfoWindow.MainWindow, form.UI.TargetSelectionDialog.Window,
                form.UI.PlayerInfoWindow.MainWindow, form.UI.CombatScanner.CombatScannerWindow, form.UI.CombatUnitInfo.MainWindow,
            }.Select(static window => $"{window.Name} {WindowPlace.Of(window)}"),
        ];

    private protected static WindowPlace MoveEventsAndMinimizeWorldMap(MainForm form)
    {
        Window events = form.UI.PlayerInfoWindow.MainWindow;
        Press(form, control: Child(form.UI.ScannerWindow.MainWindow, name: "SMinIcon"));
        Drag(form, panel: events, byX: -60, byY: 0);
        WindowPlace moved = WindowPlace.Of(events);
        Assert.Equal((60, false), (moved.RightOffset, form.UI.ScannerWindow.MainWindow.Visible));
        return moved;
    }

    private protected static void ResizeWindow(MainForm form, HeadlessDisplayHost displayHost, int width, int height)
    {
        displayHost.ResizeImage(width, height);
        form.Resize(width, height);
        TitleSceneSizeTests.Step(form);
        Assert.Equal((width, height), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
    }

    // The headless host has one size for the image and the window, so the way back to the window tells its size.
    private protected static void SwapFullScreen(MainForm form, HeadlessDisplayHost displayHost, int windowWidth = 0, int windowHeight = 0)
    {
        bool isFullScreen = !displayHost.Fullscreen;
        if (!isFullScreen)
        {
            displayHost.ResizeImage(windowWidth, windowHeight);
        }

        form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
        TitleSceneSizeTests.Step(form);
        // The end of the first frame applies the new mode, and that resets the layout again.
        TitleSceneSizeTests.Step(form);
        Assert.Equal(isFullScreen, actual: displayHost.Fullscreen);
    }

    private protected static void ApplyVideoMode(MainForm form, bool isFullScreen)
    {
        VideoDialog video = form.UI.VideoDialog;
        video.ShowModes();
        video.FullscreenCheckBox.Checked = isFullScreen;
        video.FullscreenCBChange(video.FullscreenCheckBox);
        video.ApplyBtnClick();
        video.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
    }
}

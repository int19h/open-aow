using System.Diagnostics;
using System.Text;
using Aow.Game.Host;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 814. The wheel over the open game: the world map, a battle, a list, a dialog and the small map.</summary>
public sealed class WheelMapTests(ITestOutputHelper output)
{
    private const int ShiftKey = 1;

    // The way of a notch while the device is not known: one unit of ten points.
    private const int FirstNotch = 10;

    // The left part of the screen in the middle of its height shows the map and no panel.
    private static readonly (int X, int Y) s_map = (200, 240);

    private readonly ITestOutputHelper _output = output;

    [InstalledFact]
    public void TheWheelMovesTheWorldMapAndABattle() => BootWorld((form, host) =>
    {
        CheckMap(form, host);
        EventWindowBattleTestBase.StartBattle(form, report: new StringBuilder());
        // The turn button does this when its animation at the start of a turn ends.
        form.UI.General.Manager.OverlayPriority = 0;
        TitleSceneSizeTests.Step(form);
        Assert.NotNull(form.UI.Engine.StrategicMap.CombatMap);
        CheckMap(form, host);
    });

    private static void CheckMap(MainForm form, HeadlessDisplayHost host)
    {
        Assert.Equal(FingerDragTarget.Map, form.DragAt(s_map.X, s_map.Y).Target);
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int startX, int startY) = CenterView(form);

        // Eight small events of a trackpad, of 2.5 and 1.25 pixels. The map goes by steps of two pixels.
        for (int i = 0; i < 8; i++)
        {
            host.Wheel(0.125f, s_map.X, s_map.Y, sink: form, sideways: -0.25f, milliseconds: 1_000 + ((ulong)i * 10));
            Assert.Equal((0, 0), ((viewer.SceneX - startX) % 2, (viewer.SceneY - startY) % 2));
        }

        Assert.Equal((startX - 20, startY - 10), (viewer.SceneX, viewer.SceneY));

        // The first notch after a trackpad goes as far as the fingers. Then the wheel is known.
        (startX, startY) = CenterView(form);
        host.Wheel(-1, s_map.X, s_map.Y, sink: form);
        Assert.Equal((startX, startY + FirstNotch), (viewer.SceneX, viewer.SceneY));
        (startX, startY) = CenterView(form);
        host.Wheel(-1, s_map.X, s_map.Y, sink: form);
        Assert.Equal((startX, startY + WheelUnit.NotchDistance), (viewer.SceneX, viewer.SceneY));
        host.Modifiers = ShiftKey;
        host.Wheel(-1, s_map.X, s_map.Y, sink: form);
        host.Modifiers = 0;
        Assert.Equal((startX + WheelUnit.NotchDistance, startY + WheelUnit.NotchDistance), (viewer.SceneX, viewer.SceneY));

        // No scroll goes past an edge, and the way back starts at once.
        host.Wheel(1_000, s_map.X, s_map.Y, sink: form, sideways: -1_000);
        Assert.Equal((HexGeometry.ColumnPixels / 2, HexGeometry.RowPixels / 2), (viewer.SceneX, viewer.SceneY));
        host.Wheel(-1, s_map.X, s_map.Y, sink: form, sideways: 1);
        Assert.Equal(((HexGeometry.ColumnPixels / 2) + WheelUnit.NotchDistance, (HexGeometry.RowPixels / 2) + WheelUnit.NotchDistance), (viewer.SceneX, viewer.SceneY));
        GameMap map = viewer.HexSpriteMap!;
        host.Wheel(-1_000, s_map.X, s_map.Y, sink: form, sideways: 1_000);
        Assert.Equal((map.MaxPixelX - viewer.SceneWidth - (HexGeometry.ColumnPixels / 2), map.MaxPixelY - viewer.SceneHeight - (HexGeometry.RowPixels / 2)), (viewer.SceneX, viewer.SceneY));
    }

    [InstalledFact]
    public void AListOverTheMapTakesOnlyTheGesturesThatStartOnIt() => BootWorld((form, host) =>
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        ListBox list = AddWindowWithList(form, isModal: false);
        (int startX, int startY) = CenterView(form);

        host.Wheel(1, s_map.X, s_map.Y, sink: form, milliseconds: 1_000);
        host.Wheel(-2, 25, 245, sink: form, milliseconds: 1_100);
        Assert.Equal(0, list.FirstShownItem);
        int movedY = startY - FirstNotch + (2 * WheelUnit.NotchDistance);
        Assert.Equal((startX, movedY), (viewer.SceneX, viewer.SceneY));

        host.Wheel(-2, 25, 245, sink: form, milliseconds: 2_000);
        host.Wheel(-1, s_map.X, s_map.Y, sink: form, milliseconds: 2_100);
        Assert.Equal(3, list.FirstShownItem);
        Assert.Equal((startX, movedY), (viewer.SceneX, viewer.SceneY));
    });

    [InstalledFact]
    public void TheMapWaitsWhenTheListOfAGestureCloses() => BootWorld((form, host) =>
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        ListBox list = AddWindowWithList(form, isModal: true);
        (int startX, int startY) = CenterView(form);
        ulong time = 1_000;
        Scroll(-1);
        Assert.Equal(1, list.FirstShownItem);
        list.Window.Visible = false;
        for (int i = 0; i < 20; i++)
        {
            Scroll(-0.5f);
        }

        Assert.Equal((startX, startY), (viewer.SceneX, viewer.SceneY));
        for (int i = 0; i < 5; i++)
        {
            Scroll(-0.5f);
        }

        Assert.True(viewer.SceneY > startY);

        // A new day asks again at once, in the middle of a gesture whose window closes with it.
        list.Window.Visible = true;
        time += 1_000;
        Scroll(-1);
        Assert.Equal(2, list.FirstShownItem);
        (startX, startY) = CenterView(form);
        list.Window.Visible = false;
        form.UI.Engine.StrategicMap.Day++;
        Scroll(-0.5f);
        Scroll(-0.5f);
        Assert.Equal((startX, startY + 10), (viewer.SceneX, viewer.SceneY));

        void Scroll(float y)
        {
            time += 50;
            host.Wheel(y, 25, 245, sink: form, milliseconds: time);
        }
    });

    [InstalledFact]
    public void TheMapStandsStillUnderADialog() => BootWorld((form, host) =>
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int startX, int startY) = CenterView(form);
        // The dialog opens in the middle of a gesture that moves the map.
        host.Wheel(0.5f, s_map.X, s_map.Y, sink: form, milliseconds: 1_000);
        (int movedX, int movedY) = (viewer.SceneX, viewer.SceneY);
        Assert.NotEqual((startX, startY), (movedX, movedY));
        ListBox list = AddWindowWithList(form, isModal: true);
        host.Wheel(0.5f, s_map.X, s_map.Y, sink: form, sideways: 0.5f, milliseconds: 1_010);
        host.Wheel(1, s_map.X, s_map.Y, sink: form, sideways: 1, milliseconds: 2_000);
        Assert.Equal((movedX, movedY), (viewer.SceneX, viewer.SceneY));
        host.Wheel(-1, 25, 245, sink: form, milliseconds: 3_000);
        Assert.Equal(1, list.FirstShownItem);
        Assert.Equal((movedX, movedY), (viewer.SceneX, viewer.SceneY));
    });

    // The small map does nothing with a wheel, and does not pass it on to the map.
    [InstalledFact]
    public void TheWheelOverTheSmallMapDoesNothing() => BootWorld((form, host) =>
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int startX, int startY) = CenterView(form);
        Scanner scanner = form.UI.ScannerWindow.Scanner;
        (int x, int y) = (scanner.AbsoluteLeft + (scanner.WinWidth / 2), scanner.AbsoluteTop + (scanner.WinHeight / 2));
        Assert.Equal(FingerDragTarget.Mouse, form.DragAt(x, y).Target);
        host.Wheel(1, x, y, sink: form, sideways: 1);
        host.Wheel(0.5f, x, y, sink: form, sideways: 0.5f);
        Assert.Equal((startX, startY), (viewer.SceneX, viewer.SceneY));
    });

    // The events only move two numbers. The frame after them draws the map once.
    [InstalledFact]
    public void TwoHundredEventsInOneFrameCostOneDrawing() => BootWorld((form, host) =>
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int startX, int startY) = CenterView(form);
        for (int i = 0; i < 20; i++)
        {
            // The first rounds are for the compiler.
            _ = Round(count: i % 2 == 0 ? 200 : 1, round: i);
        }

        TimeSpan eventsTime = default, manyTime = default, oneTime = default;
        for (int i = 20; i < 60; i += 2)
        {
            (TimeSpan events, TimeSpan frame) = Round(count: 200, round: i);
            (eventsTime, manyTime) = (eventsTime + events, manyTime + frame);
            oneTime += Round(count: 1, round: i + 1).Frame;
        }

        _output.WriteLine($"200 events {eventsTime.TotalMilliseconds / 20:F3} ms, the frame after them {manyTime.TotalMilliseconds / 20:F2} ms, the frame after one event {oneTime.TotalMilliseconds / 20:F2} ms");

        (TimeSpan Events, TimeSpan Frame) Round(int count, int round)
        {
            (viewer.SceneX, viewer.SceneY) = (startX, startY);
            TitleSceneSizeTests.Step(form);
            long presented = form.Display.PresentedFrames;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                // All of the events together go as far as the single one.
                host.Wheel(-2.5f / count, s_map.X, s_map.Y, sink: form, milliseconds: ((ulong)round * 10_000) + (ulong)i);
            }

            TimeSpan events = Stopwatch.GetElapsedTime(start);
            Assert.Equal(presented, form.Display.PresentedFrames);
            Assert.InRange(viewer.SceneY - startY, low: 22, high: 26);
            start = Stopwatch.GetTimestamp();
            TitleSceneSizeTests.Step(form);
            Assert.Equal(presented + 1, form.Display.PresentedFrames);
            return (events, Stopwatch.GetElapsedTime(start));
        }
    });

    // The middle of the map, with room to every side, on even pixels.
    private static (int X, int Y) CenterView(MainForm form)
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        GameMap map = viewer.HexSpriteMap!;
        viewer.SceneX = (map.MaxPixelX - viewer.SceneWidth) / 4 * 2;
        viewer.SceneY = (map.MaxPixelY - viewer.SceneHeight) / 4 * 2;
        return (viewer.SceneX, viewer.SceneY);
    }

    // A small window with a list of nine rows that shows three, at the left edge of the screen.
    private static ListBox AddWindowWithList(MainForm form, bool isModal)
    {
        Window window = new(null);
        Place(window, owner: form.UI.General.Manager, 20, 240, 80, 60);
        window.SetPriorityWithoutReorder(int.MaxValue);
        window.Modal = isModal;
        ListBox list = new(null);
        Place(list, owner: window, 0, 0, 80, 60);
        list.VisibleRows = 3;
        list.ItemHeight = 20;
        for (int i = 0; i < 9; i++)
        {
            _ = list.Items.Add($"item{i}");
        }

        Assert.Same(window, form.UI.General.Manager.WindowUnder(25, 245));
        return list;
    }

    private static void Place(UIComponent component, UIComponent owner, int left, int top, int width, int height)
    {
        component.SetWinLeftWithoutInvalidate(left);
        component.SetWinTopWithoutInvalidate(top);
        component.SetWinWidthWithoutInvalidate(width);
        component.SetWinHeightWithoutInvalidate(height);
        component.SetOwner(owner);
    }

    private static void BootWorld(Action<MainForm, HeadlessDisplayHost> body)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, host) =>
        {
            for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            body(form, host);
        });
}

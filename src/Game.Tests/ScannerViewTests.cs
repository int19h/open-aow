using System.Collections.Immutable;
using System.Text;
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 785. The hex under the middle of the box on the small map stands in the middle of the view, on the world map and in a battle.</summary>
public sealed class ScannerViewTests
{
    // A hex has 32 pixels, its middle lies 24 pixels right of its column and 16 below its row, and an odd column
    // stands 16 pixels lower. The view stops 16 pixels before the edge of the map.
    private const int HexPixels = 32, MiddleX = 24, MiddleY = 16, MapEdge = 16;
    private const int WorldBorder = 6, BattleSideBorder = 8;

    private static readonly ImmutableArray<(int Width, int Height)> s_images = [(640, 480), (734, 372), (852, 393), (1_920, 1_080)];

    [InstalledFact]
    public void APressAndADragPutTheHexInTheMiddleOfTheView() => BootWorld(static form =>
    {
        UIContext ui = form.UI;
        foreach ((int width, int height) in s_images)
        {
            WindowLayoutCheck.Resize(form, width, height);
            CheckScanner(form, scanner: ui.ScannerWindow.Scanner, border: WorldBorder);
            CheckLevelChange(form);
        }

        CheckFinger(form, scanner: ui.ScannerWindow.Scanner, border: WorldBorder);

        StartBattle(form);
        foreach ((int width, int height) in s_images)
        {
            WindowLayoutCheck.Resize(form, width, height);
            CheckScanner(form, scanner: ui.CombatScanner.Scanner, border: BattleSideBorder);
        }

        CheckFinger(form, scanner: ui.CombatScanner.Scanner, border: BattleSideBorder);
        WindowLayoutCheck.Resize(form, 3_840, 2_160);
        CheckMapInTheMiddle(form, scanner: ui.CombatScanner.Scanner, border: BattleSideBorder);
    });

    // A tap and a drag of a finger move the view, so the small map asks for no completed tap.
    private static void CheckFinger(MainForm form, Scanner scanner, int border)
    {
        WindowLayoutCheck.Resize(form, 1_212, 480);
        SmallMap map = new(form, scanner, border);
        TouchInput touch = new(form);
        (int x, int y) = (scanner.WinWidth / 4, map.Bottom / 3);
        touch.Tap(map.Left + x, map.Top + y);
        map.AssertView(x, y);
        map.AssertBox();
        (int startX, int startY) = (scanner.WinWidth / 3, map.Bottom * 2 / 3);
        touch.Swipe(map.Left + startX, map.Top + startY);
        map.AssertView(startX + TouchInput.SwipeLength, startY);
        map.AssertBox();
    }

    // The view is larger than the map, which stands in its middle wherever the player presses.
    private static void CheckMapInTheMiddle(MainForm form, Scanner scanner, int border)
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        GameMap shown = viewer.HexSpriteMap!;
        Assert.InRange(shown.MaxPixelX, low: 1, high: viewer.SceneWidth - 1);
        Assert.InRange(shown.MaxPixelY, low: 1, high: viewer.SceneHeight - 1);
        SmallMap map = new(form, scanner, border);
        foreach ((int x, int y) in map.Places())
        {
            Press(form, x: map.Left + x, y: map.Top + y);
            map.AssertBox();
            (int middleX, int middleY) = viewer.MiddlePixel;
            Assert.InRange(middleX - (shown.MaxPixelX / 2), low: -1, high: 1);
            Assert.InRange(middleY - (shown.MaxPixelY / 2), low: -1, high: 1);
        }
    }

    // The player holds the mouse button while a key shows another level. The drag goes on there.
    private static void CheckLevelChange(MainForm form)
    {
        StrategicMap world = form.UI.Engine.StrategicMap;
        SmallMap map = new(form, scanner: form.UI.ScannerWindow.Scanner, border: WorldBorder);
        Assert.True(world.MapContainer.LevelCount > 1);
        (int X, int Y)[] places = [.. map.Places()];
        ((int startX, int startY), (int endX, int endY)) = (places[7], places[^8]);
        form.MouseDown(MouseButton.Left, shift: default, x: map.Left + startX, y: map.Top + startY);
        world.ViewLevel(1);
        TitleSceneSizeTests.Step(form);
        map.AssertView(startX, startY);
        map.AssertBox();
        form.MouseMove(shift: default, x: map.Left + endX, y: map.Top + endY);
        TitleSceneSizeTests.Step(form);
        Assert.Equal(1, form.UI.MapWindow.MapViewer.SceneL);
        map.AssertView(endX, endY);
        map.AssertBox();
        form.MouseUp(MouseButton.Left, shift: default, x: map.Left + endX, y: map.Top + endY);
        world.ViewLevel(0);
        TitleSceneSizeTests.Step(form);
    }

    private static void CheckScanner(MainForm form, Scanner scanner, int border)
    {
        SmallMap map = new(form, scanner, border);
        (int X, int Y)[] places = [.. map.Places()];
        Assert.True(places.Length >= 25);
        foreach ((int x, int y) in places)
        {
            form.MouseDown(MouseButton.Left, shift: default, x: map.Left + x, y: map.Top + y);
            map.AssertView(x, y);
            form.MouseUp(MouseButton.Left, shift: default, x: map.Left + x, y: map.Top + y);
            TitleSceneSizeTests.Step(form);
            map.AssertView(x, y);
            map.AssertBox();
        }

        // A view a few pixels beside the hex comes back to its middle, although the box stays where it is.
        (int middleX, int middleY) = (scanner.WinWidth / 2, map.Bottom / 2);
        Press(form, x: map.Left + middleX, y: map.Top + middleY);
        form.UI.MapWindow.MapViewer.SceneX += 6;
        TitleSceneSizeTests.Step(form);
        Press(form, x: map.Left + middleX, y: map.Top + middleY);
        map.AssertView(middleX, middleY);

        // A drag from the first row of the small map leaves its window where it is.
        (int, int) corner = (map.Left, map.Top);
        form.MouseDown(MouseButton.Left, shift: default, x: map.Left + places[0].X, y: map.Top + places[0].Y);
        foreach ((int x, int y) in places.Reverse())
        {
            form.MouseMove(shift: default, x: map.Left + x, y: map.Top + y);
            Assert.Equal(corner, (map.Left, map.Top));
            map.AssertView(x, y);
            TitleSceneSizeTests.Step(form);
            map.AssertView(x, y);
            map.AssertBox();
        }

        form.MouseUp(MouseButton.Left, shift: default, x: map.Left + places[0].X, y: map.Top + places[0].Y);
    }

    [InstalledFact]
    public void TheBoxFollowsTheView() => BootWorld(static form =>
    {
        UIContext ui = form.UI;
        HexSpriteMapViewer viewer = ui.MapWindow.MapViewer;
        SmallMap world = new(form, scanner: ui.ScannerWindow.Scanner, border: WorldBorder);
        foreach ((int width, int height) in s_images)
        {
            WindowLayoutCheck.Resize(form, width, height);
            CheckMoves(form, map: world);

            // The view of the battlefield leaves the box of the world map alone.
            (int sceneX, int sceneY) = (viewer.SceneX, viewer.SceneY);
            StartBattle(form);
            (int Left, int Top, int Width, int Height) box = Box(ui.ScannerWindow.Scanner);
            CheckMoves(form, map: new SmallMap(form, scanner: ui.CombatScanner.Scanner, border: BattleSideBorder));
            Assert.Equal(box, Box(ui.ScannerWindow.Scanner));
            EventWindowBattle670Tests.EndBattle(form, report: new StringBuilder());
            ui.Engine.StrategicMap.ChangeViewTo(sceneX, sceneY, 0);
            TitleSceneSizeTests.Step(form);
            world.AssertBox();
        }
    });

    private static void CheckMoves(MainForm form, SmallMap map)
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        GameMap shown = viewer.HexSpriteMap!;
        for (int step = 0; step <= 12; step++)
        {
            viewer.SceneX = step * (shown.MaxPixelX + 7) / 12;
            viewer.SceneY = step * (shown.MaxPixelY + 11) / 12;
            TitleSceneSizeTests.Step(form);
            map.AssertBox();
        }

        // The pointer at the edge of the image scrolls the map, and two fingers move it.
        (int right, int bottom) = (form.UI.General.Manager.WinWidth - 1, form.UI.General.Manager.WinHeight - 1);
        foreach ((int x, int y) in new[] { (0, 0), (0, 0), (0, 0), (right, bottom), (right, bottom), (0, bottom), (right, 0) })
        {
            form.ScrollMap(x, y);
            TitleSceneSizeTests.Step(form);
            map.AssertBox();
        }

        for (int i = 0; i < 5; i++)
        {
            form.Pan(37, 23);
            TitleSceneSizeTests.Step(form);
            map.AssertBox();
        }
    }

    [InstalledFact]
    public void TheEmulatedOriginalKeepsItsPixels() => BootWorld(static form =>
    {
        using EmulatedOriginalBugs emulated = new(isOn: true);
        Scanner scanner = form.UI.ScannerWindow.Scanner;
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int columns, int rows) = (scanner.Level.Width - 12, scanner.Level.Height - 12);
        Press(form, x: scanner.AbsoluteLeft + (scanner.WinWidth / 2), y: scanner.AbsoluteTop + (scanner.WinHeight / 2));
        int column = scanner.WinWidth / 2 * columns / scanner.WinWidth;
        int row = scanner.WinHeight / 2 * rows / (scanner.WinHeight - (scanner.WinHeight / rows / 2));
        int left = column - (viewer.SceneWidth / 32 / 2);
        int top = row - (viewer.SceneHeight / 32 / 2);
        Assert.Equal(((left + 6) * 33, (top + 6) * 33), (viewer.SceneX, viewer.SceneY));
        Assert.Equal((((left + 6) * 33 / 32) - 6, ((top + 6) * 33 / 32) - 6, viewer.SceneWidth / 32, viewer.SceneHeight / 32), Box(scanner));
        Assert.Equal((scanner.TileBoxHeight + 2) * scanner.WinHeight / rows, scanner.BoxRectangle.Height);
    });

    private static (int Left, int Top, int Width, int Height) Box(Scanner scanner)
        => (scanner.TileBoxLeft, scanner.TileBoxTop, scanner.TileBoxWidth, scanner.TileBoxHeight);

    private static void Press(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: default, x: x, y: y);
        form.MouseUp(MouseButton.Left, shift: default, x: x, y: y);
        TitleSceneSizeTests.Step(form);
    }

    private static void StartBattle(MainForm form)
    {
        EventWindowBattle670Tests.StartBattle(form, report: new StringBuilder());
        // The turn button does this when its animation at the start of a turn ends.
        form.UI.General.Manager.OverlayPriority = 0;
        TitleSceneSizeTests.Step(form);
    }

    private static void BootWorld(Action<MainForm> body)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            body(form);
        });

    /// <summary>The scanner with the sizes that the test counts by itself.</summary>
    private sealed class SmallMap(MainForm form, Scanner scanner, int border)
    {
        private readonly HexSpriteMapViewer _viewer = form.UI.MapWindow.MapViewer;

        public int Left => scanner.AbsoluteLeft;
        public int Top => scanner.AbsoluteTop;

        // The buttons for the levels of the world cover the last rows of the scanner.
        public int Bottom => scanner.OwnerComponent!.Children.OfType<TabPanel>().Select(static tabs => tabs.AbsoluteTop).Append(Top + scanner.WinHeight).Min() - 1 - Top;

        private int Columns => scanner.Level.Width - (2 * border);
        private int Rows => scanner.Level.Height - (2 * WorldBorder);
        private int Inset => scanner.WinHeight / Rows / 2;
        private int DrawnHeight => scanner.WinHeight - Inset;

        /// <summary>The four corners, the middle, and places between them. A check box of the world covers the last column of pixels.</summary>
        public IEnumerable<(int X, int Y)> Places()
            => from column in Enumerable.Range(0, count: 7)
               from row in Enumerable.Range(0, count: 5)
               select (column * (scanner.WinWidth - 2) / 6, row * Bottom / 4);

        /// <summary>The hex that the scanner draws at this place stands in the middle of the view, or the view is at the edge of the map.</summary>
        public void AssertView(int x, int y)
        {
            int column = x * Columns / scanner.WinWidth;
            bool isLower = column % 2 == 1;
            int row = Math.Clamp((y - (isLower ? Inset : 0)) * Rows / DrawnHeight, min: 0, max: Rows - 1);
            int middleX = ((column + border) * HexPixels) + MiddleX;
            int middleY = ((row + WorldBorder) * HexPixels) + MiddleY + (isLower ? HexPixels / 2 : 0);
            GameMap map = _viewer.HexSpriteMap!;
            Assert.Equal(
                (Expected(middleX, viewSize: _viewer.SceneWidth, mapSize: map.MaxPixelX), Expected(middleY, viewSize: _viewer.SceneHeight, mapSize: map.MaxPixelY)),
                (_viewer.SceneX, _viewer.SceneY));

            static int Expected(int middle, int viewSize, int mapSize)
                => Math.Min(Math.Max(middle - (viewSize / 2), MapEdge), mapSize - viewSize - MapEdge);
        }

        /// <summary>The middle of the box is at most half a hex from the middle of the view, in hexes and as the scanner draws it.</summary>
        public void AssertBox()
        {
            (double viewX, double viewY) = (Middle(_viewer.SceneX, viewSize: _viewer.SceneWidth, mapSize: _viewer.HexSpriteMap!.MaxPixelX), Middle(_viewer.SceneY, viewSize: _viewer.SceneHeight, mapSize: _viewer.HexSpriteMap!.MaxPixelY));
            (double columns, double rows) = (((viewX - 8) / HexPixels) - border, (viewY / HexPixels) - WorldBorder);
            Assert.Equal((1, 1), (scanner.TileBoxWidth % 2, scanner.TileBoxHeight % 2));
            Assert.InRange(scanner.TileBoxWidth - (_viewer.SceneWidth / (double)HexPixels), -1, 1);
            Assert.InRange(scanner.TileBoxHeight - (_viewer.SceneHeight / (double)HexPixels), -1, 1);
            Assert.InRange(scanner.TileBoxLeft + (scanner.TileBoxWidth / 2.0) - columns, -0.5, 0.5);
            Assert.InRange(scanner.TileBoxTop + (scanner.TileBoxHeight / 2.0) - rows, -0.5, 0.5);

            // The pixels of the scanner round each edge of the box by less than one.
            SizedRectangle box = scanner.BoxRectangle;
            double halfColumn = scanner.WinWidth / 2.0 / Columns, halfRow = DrawnHeight / 2.0 / Rows;
            Assert.InRange(box.Left + (box.Width / 2.0) - (columns * scanner.WinWidth / Columns), -1 - halfColumn, 1 + halfColumn);
            Assert.InRange(box.Top + (box.Height / 2.0) - (rows * DrawnHeight / Rows), -1 - halfRow, 1 + halfRow);

            // A map that is smaller than the view stands in its middle.
            static double Middle(int scene, int viewSize, int mapSize)
                => viewSize > mapSize - (2 * MapEdge) ? mapSize / 2.0 : scene + (viewSize / 2);
        }
    }
}

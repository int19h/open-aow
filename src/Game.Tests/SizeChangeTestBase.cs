using System.Collections.Immutable;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Turns the image of a running game to other sizes, as a tablet, a window and a phone do (issue 824).</summary>
public abstract class SizeChangeTestBase : SidePanelTestBase
{
    // The largest move that the rounding of two halves and of the even steps explains.
    private const int Rounding = 3;

    // Both ways of holding two tablets, a phone with a small image, and two windows.
    private static readonly ImmutableArray<(int Width, int Height)> s_sizes = [(1_366, 1_024), (1_024, 1_366), (1_133, 744), (744, 1_133), (852, 393), (800, 600), (1_920, 1_080)];

    /// <summary>Every size to the next one and back. Rows of random sizes have the other steps (SizeChange824Tests).</summary>
    private protected static ImmutableArray<((int Width, int Height) Start, (int Width, int Height) End)> SizePairs { get; }
        = [.. s_sizes.Zip([.. s_sizes[1..], s_sizes[0]]).SelectMany(static step => (((int, int), (int, int))[])[(step.First, step.Second), (step.Second, step.First)])];

    private protected static void Turn(MainForm form, HeadlessDisplayHost displayHost, (int Width, int Height) size)
        => ResizeWindow(form, displayHost: displayHost, width: size.Width, height: size.Height);

    /// <summary>The loaded game without the message of the new turn.</summary>
    private protected static void EnterWorld(MainForm form)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        form.UI.Engine.Hooks.SuppressAI = true;
        form.UI.NewTurnDialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
    }

    /// <summary>Moves the view to this part of the way from the first pixel of the map to the last one.</summary>
    private protected static void Look(MainForm form, int percentX, int percentY)
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        GameMap map = viewer.HexSpriteMap!;
        viewer.SceneX = (map.MaxPixelX - viewer.SceneWidth) * percentX / 100;
        viewer.SceneY = (map.MaxPixelY - viewer.SceneHeight) * percentY / 100;
        TitleSceneSizeTests.Step(form);
    }

    /// <summary>Moves the view so that the sprite stands at this part of the picture, as far as the edges of the map let it.</summary>
    private protected static void PutInView(MainForm form, HexSprite sprite, int percentX, int percentY)
    {
        HexSpriteMapViewer viewer = form.UI.MapWindow.MapViewer;
        (int x, int y) = MiddleOf(sprite);
        viewer.SceneL = sprite.HexLevel;
        viewer.SceneX = x - (viewer.SceneWidth * percentX / 100);
        viewer.SceneY = y - (viewer.SceneHeight * percentY / 100);
        TitleSceneSizeTests.Step(form);
    }

    /// <summary>A unit of a battle, which the player at the screen has selected.</summary>
    private protected static void SelectUnit(CombatMap combatMap, TacticalBattleUnitHexSprite unit)
    {
        combatMap.SetSeatedCombatPlayer(unit.Unit.CombatPlayer);
        combatMap.Selection.UnselectLocation();
        combatMap.Selection.SelectLocationHexSprite(unit);
    }

    private protected static TacticalBattleUnitHexSprite FirstUnit(CombatMap combatMap)
    {
        MapLevel level = combatMap.MapContainer[0];
        return Enumerable.Range(0, count: level.Width * level.Height)
            .Select(index => level.GetField(index % level.Width, index / level.Width).FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId))
            .OfType<TacticalBattleUnitHexSprite>()
            .First();
    }

    private protected static bool IsInView(MainForm form, HexSprite sprite)
    {
        SceneView view = SceneView.Of(form);
        (int x, int y) = MiddleOf(sprite);
        return view.Level == sprite.HexLevel && x >= view.X && x < view.X + view.Width && y >= view.Y && y < view.Y + view.Height;
    }

    private static PixelPoint MiddleOf(HexSprite sprite)
    {
        (int x, int y) = HexGeometry.HexToPixel(sprite.HexX, sprite.HexY);
        return new PixelPoint(x + (ScenePlace / 2), y + (ScenePlace / 2));
    }

    /// <summary>What the map shows.</summary>
    private protected readonly record struct SceneView(int X, int Y, int Level, int Width, int Height, int MiddleX, int MiddleY, int MapWidth, int MapHeight)
    {
        public static SceneView Of(MainForm form)
        {
            MapWindow window = form.UI.MapWindow;
            HexSpriteMapViewer viewer = window.MapViewer;
            Assert.Equal((window.MainWindow.WinWidth - 24, window.MainWindow.WinHeight - 24), (viewer.SceneWidth, viewer.SceneHeight));
            (int middleX, int middleY) = viewer.MiddlePixel;
            GameMap map = viewer.HexSpriteMap!;
            return new(viewer.SceneX, viewer.SceneY, viewer.SceneL, viewer.SceneWidth, viewer.SceneHeight, MiddleX: middleX, MiddleY: middleY, MapWidth: map.MaxPixelX, MapHeight: map.MaxPixelY);
        }

        public bool IsAtEdge => IsAtEnd(X, length: Width, mapLength: MapWidth) || IsAtEnd(Y, length: Height, mapLength: MapHeight);

        /// <summary>This pixel of the map stands in the middle, or as near to it as the edges of the map let it.</summary>
        public void AssertMiddle(int x, int y)
        {
            AssertNear(Nearest(x, length: Width, mapLength: MapWidth), actual: MiddleX);
            AssertNear(Nearest(y, length: Height, mapLength: MapHeight), actual: MiddleY);
        }

        private static void AssertNear(int expected, int actual) => Assert.InRange(actual, low: expected - Rounding, high: expected + Rounding);

        // The view stops half a hex before the edge of the map. A map that is smaller than the view stands in its middle.
        private static int Nearest(int middle, int length, int mapLength)
        {
            int first = (ScenePlace / 2) + (length / 2);
            int last = mapLength - first;
            return first > last ? mapLength / 2 : Math.Clamp(middle, min: first, max: last);
        }

        private static bool IsAtEnd(int start, int length, int mapLength) => start <= ScenePlace / 2 || start + length >= mapLength - (ScenePlace / 2);
    }
}

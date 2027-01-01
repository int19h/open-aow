using System.Buffers.Binary;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. The window of the automatic battle and of a battle replay on an image lower than 480 rows. It leaves out
/// the picture of the two fighting units at the top, and every party and every button is in the image.
/// </summary>
public sealed class SmallBattleWindowTests
{
    private const int FullHeight = 460;

    // The hex of the battle and the six around it.
    private const int MostParties = 7;

    [InstalledFact]
    public void TwoPartiesAreInTheImageAndEveryButtonTakesATap() => Watch(partyCount: 2);

    [InstalledFact]
    public void FivePartiesAreInTheImageAndEveryButtonTakesATap() => Watch(partyCount: 5);

    [InstalledFact]
    public void SevenPartiesAreInTheImageAndEveryButtonTakesATap() => Watch(partyCount: MostParties);

    private static void Watch(int partyCount)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            Fight(form, partyCount);
            FastBattleWindow battle = form.UI.FastBattleWindow;
            Window window = battle.MainWindow;
            CombatViewer viewer = Viewer(battle);
            CombatLogbook logbook = viewer.Logbook;
            battle.PauseBtnClick();
            CheckWindow(form, pictureName: $"battle-{partyCount}");
            string[] full = WindowLayoutCheck.Layout(window);
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                CheckWindow(form, pictureName: $"battle-{partyCount}");

                Tap(form, control: battle.FindComponent("FinalView"));
                Assert.Equal(viewer.EndPosition, viewer.Position);
                Tap(form, control: battle.FindComponent("PlayBtn"));
                Run(form, count: 60);
                CheckWindow(form, pictureName: $"battle-{partyCount}-end");

                Tap(form, control: battle.FindComponent("InitialView"));
                Assert.Equal(0, viewer.Position);
                Tap(form, control: battle.FindComponent("PauseBtn"));
                Assert.True(viewer.Status.Contains(CombatViewerStatuses.Paused));
                Tap(form, control: battle.FindComponent("PlayBtn"));
                Assert.False(viewer.Status.Contains(CombatViewerStatuses.Paused));
                Tap(form, control: battle.FindComponent("CloseBut"));
                Assert.False(window.Visible);

                CombatEventLog log = new(null, holder: form.UI.Engine.StrategicMap);
                log.SetCombatLogbook(logbook);
                form.UI.Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: null);
                Run(form, count: 5);
                battle.PauseBtnClick();
                Assert.True(window.Visible);
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            TitleSceneSizeTests.Step(form);
            WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(window));
        });

    [InstalledFact]
    public void TheWallsMoveWithTheParties()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            Fight(form, partyCount: MostParties);
            FastBattleWindow battle = form.UI.FastBattleWindow;
            battle.PauseBtnClick();
            CombatData data = Viewer(battle).Combat.CombatData;
            ushort[] open = Walls(form, window: battle.MainWindow, hiddenRowCount: 0);
            data.WallType = (int)WallType.Stone;
            foreach ((string name, int[] walledParties) in new[] { ("center", [0]), ("sides", new[] { 0, 2, 4, 6 }) })
            {
                for (int i = 0; i < MostParties; i++)
                {
                    data.Parties[(byte)i].Wall = walledParties.Contains(i) ? (int)WallType.Stone : (int)WallType.None;
                }

                WindowLayoutCheck.Resize(form, 640, 480);
                WindowLayoutCheck.Draw(form, pictureName: $"battle-walls-{name}");
                ushort[] walls = Walls(form, window: battle.MainWindow, hiddenRowCount: 0);
                Assert.NotEqual(open, walls);
                foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    WindowLayoutCheck.Draw(form, pictureName: $"battle-walls-{name}");
                    Assert.Equal(walls, Walls(form, window: battle.MainWindow, hiddenRowCount: FullHeight - battle.MainWindow.WinHeight));
                }
            }
        });

    /// <summary>Issue 788. The text with the round and the result lies over the middle party where it has no row above it.</summary>
    [InstalledFact]
    public void TheTextOfTheBattleIsOnEveryImage()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            Fight(form, partyCount: MostParties);
            FastBattleWindow battle = form.UI.FastBattleWindow;
            battle.PauseBtnClick();
            CombatData data = Viewer(battle).Combat.CombatData;
            foreach ((int width, int height) in new[] { (640, 480) }.Concat(WindowLayoutCheck.SmallImages).Append((640, 344)).Append((640, 346)))
            {
                WindowLayoutCheck.Resize(form, width, height);
                int labelTop = 115 - (FullHeight - battle.MainWindow.WinHeight);
                int top = labelTop >= 0 ? labelTop : 5;
                Rect text = new(260, top, 320, top + 8);
                // The label takes the text in one frame and shows it in the next one.
                data.Header = "";
                Run(form, count: 2);
                ushort[] empty = Pixels(form, window: battle.MainWindow, hiddenRowCount: 0, strips: [text]);
                data.Header = "MMMMMMMM";
                Run(form, count: 2);
                ushort[] shown = Pixels(form, window: battle.MainWindow, hiddenRowCount: 0, strips: [text]);
                int changedCount = empty.Zip(shown).Count(static pair => pair.First != pair.Second);
                Assert.True(changedCount > 100, userMessage: $"{width}x{height}: {changedCount}");
            }
        });

    private static CombatViewer Viewer(FastBattleWindow battle)
        => (CombatViewer)MemberNames.Field(typeof(FastBattleWindow), name: "_viewer")!.GetValue(battle)!;

    private static void CheckWindow(MainForm form, string pictureName)
    {
        WindowLayoutCheck.Draw(form, pictureName);
        // The original has a second pause button, which does nothing, under the one that works.
        Assert.Equal(["PauseBtn2"], WindowLayoutCheck.Faults(form, window: form.UI.FastBattleWindow.MainWindow)
            .Select(static fault => fault.Split(' ')[0].Split('/')[^1]));
    }

    private static void Tap(MainForm form, Component? control)
    {
        UIComponent button = Assert.IsAssignableFrom<UIComponent>(control);
        int x = button.AbsoluteLeft + (button.WinWidth / 2);
        int y = button.AbsoluteTop + (button.WinHeight / 2);
        form.MouseDown(MouseButton.Left, shift: default, x, y);
        form.MouseUp(MouseButton.Left, shift: default, x, y);
        TitleSceneSizeTests.Step(form);
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    // The seated player attacks an army that has armies on the hexes around it. A unit name is one of the current language.
    internal static void Fight(MainForm form, int partyCount, string? unitName = null)
    {
        UIContext ui = form.UI;
        for (int i = 0; i < 60 && ui.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        ui.Engine.Hooks.SuppressAI = true;
        ui.NewTurnDialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        StrategicMap map = ui.Engine.StrategicMap;
        ui.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysFastBattle);
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId enemy = map.Players.GameIds.First(player => player != human && map.Players[player].Status == PlayerStatus.Playing);
        map.Players.SetDiplomaticRelation(human, otherPlayer: enemy, relation: DiplomaticRelation.War);

        // The attacked army is the first, and the attacker is the second.
        ArmyHexSprite[] armies = [.. Enumerable.Range(0, count: partyCount).Select(index => Raise(map, player: index % 2 == 0 ? enemy : human, unitCount: index == 0 ? 8 : 1 + index, unitName: unitName))];
        HexPosition[] hexes = Place(map, armies: armies);
        MovePath path = [];
        _ = path.AddMapCoordinate(hexes[0].X, hexes[0].Y, mapLevel: 0);
        _ = path.AddMapCoordinate(hexes[1].X, hexes[1].Y, mapLevel: 0);
        ArmyCombatMoveTokenEvent move = ArmyHexSprite.CreateArmyCombatMoveTokenEvent(armies[1], units: TroopSelection.All(armies[1].Army), path, mode: ArmyMoveModes.None)!;
        map.TokenManager.GetTokenControl(human).AddEvent(move);
        for (int i = 0; i < 500 && !ui.FastBattleWindow.MainWindow.Visible; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Assert.True(ui.FastBattleWindow.MainWindow.Visible);
    }

    private static HexPosition[] Place(StrategicMap map, ArmyHexSprite[] armies)
    {
        MapLevel level = map.MapContainer[0];
        for (int y = 5; y < level.Height - 5; y++)
        {
            for (int x = 5; x < level.Width - 5; x++)
            {
                HexPosition[] hexes = [.. Enumerable.Range(0, count: armies.Length).Select(hexNumber => HexGeometry.CenterHexNumberToHex(x, y, hexNumber))];
                if (Enumerable.Range(0, count: MostParties).Select(hexNumber => HexGeometry.CenterHexNumberToHex(x, y, hexNumber)).All(hex => level.GetField(hex.X, hex.Y).FindArmyHexSprite() is null)
                    && armies.Zip(hexes).All(static pair => pair.First.Army.CanPlace(pair.Second.X, pair.Second.Y, mapLevel: 0)))
                {
                    Assert.All(armies.Zip(hexes), pair => Assert.True(map.PlaceHex(pair.First, pair.Second.X, pair.Second.Y, mapLevel: 0)));
                    return hexes;
                }
            }
        }

        throw new InvalidOperationException("The map has no seven free hexes beside each other.");
    }

    private static ArmyHexSprite Raise(StrategicMap map, PlayerId player, int unitCount, string? unitName)
    {
        ArmyHexSprite army = new(null) { Holder = map };
        army.Army.SetPlayer(player);
        for (int i = 0; i < unitCount; i++)
        {
            Unit unit = OneArmyPerHex682Tests.NewUnit(map, name: unitName ?? (i == 1 ? "Red Dragon" : "Human Swordsman"));
            unit.Player = player;
            Assert.True(army.Army.AddUnit(unit));
            unit.MovePoints = unit.Moves;
        }

        return army;
    }

    // The pixels of the two strips between the parties, where only walls are drawn.
    private static ushort[] Walls(MainForm form, Window window, int hiddenRowCount)
        => Pixels(form, window: window, hiddenRowCount: hiddenRowCount, strips: [new(12, 291, 186, 298), new(204, 233, 380, 240)]);

    private static ushort[] Pixels(MainForm form, Window window, int hiddenRowCount, Rect[] strips)
    {
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        LockedSurface surface = surfaceLock.Surface;
        List<ushort> pixels = [];
        foreach (Rect strip in strips)
        {
            for (int y = strip.Top; y < strip.Bottom; y++)
            {
                for (int x = strip.Left; x < strip.Right; x++)
                {
                    int row = window.AbsoluteTop + y - hiddenRowCount;
                    pixels.Add(BinaryPrimitives.ReadUInt16LittleEndian(surface.Data.AsSpan(surface.DataIndex + (row * surface.Pitch) + ((window.AbsoluteLeft + x) * 2))));
                }
            }
        }

        _ = back.Unlock();
        return [.. pixels];
    }
}

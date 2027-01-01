using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 676 in the whole game with a display that shows nothing. A storm takes the lock of the event windows and
/// gives it back however its event ends. Each test runs in its own process, so the engine stays off the shared
/// fixture.
/// </summary>
public abstract class StormFinish676TestBase(ITestOutputHelper output) : IsolatedGameTestBase(output)
{
    private protected sealed class MissingStorm() : IceStorm(null)
    {
        public override string StormFileName() => "EFFECTS\\MISSING.ILB";
    }

    private protected static List<MapCoordinate> OpenNeighbours(StrategicMap map, MapCoordinate center)
    {
        List<MapCoordinate> found = [];
        MapLevel level = map.MapContainer[center.MapLevel];
        for (int hexNumber = 1; hexNumber <= 6; hexNumber++)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(center.X, center.Y, hexNumber: hexNumber);
            if ((uint)x >= (uint)level.Width || (uint)y >= (uint)level.Height)
            {
                continue;
            }

            MapField field = level.GetField(x, y);
            if (field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null && field.TryGetTerrain() is TerrainType.Grass or TerrainType.Dirt or TerrainType.Steppe or TerrainType.Desert or TerrainType.Snow or TerrainType.Wasteland or TerrainType.Earth)
            {
                found.Add(new MapCoordinate(x, y, center.MapLevel));
            }
        }

        return found;
    }

    private protected static ArmyHexSprite SpriteOf(StrategicMap map, int unitId)
    {
        foreach (ArmyHexSprite sprite in ListArmies(map))
        {
            for (int i = 0; i < sprite.Army.Units.Count; i++)
            {
                if (sprite.Army.Units[i].UnitId == unitId)
                {
                    return sprite;
                }
            }
        }

        throw new InvalidOperationException($"Unit {unitId} has no army.");
    }

    private protected static IEnumerable<ArmyHexSprite> ListArmies(StrategicMap map)
    {
        for (int levelIndex = 0; levelIndex < map.MapContainer.LevelCount; levelIndex++)
        {
            MapLevel level = map.MapContainer[levelIndex];
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    MapField field = level.GetField(x, y);
                    foreach (ArmyHexSprite army in field.HexSpriteList.OfType<ArmyHexSprite>().Where(army => army.Owner == field).Distinct())
                    {
                        yield return army;
                    }
                }
            }
        }
    }

    // The player of every unit in an army on the map.
    private protected static Dictionary<int, string> ListUnits(StrategicMap map)
        => ListArmies(map).SelectMany(static army => army.Army.Units.Select(unit => (unit.UnitId, Player: $"{army.Army.Player}"))).ToDictionary(static unit => unit.UnitId, elementSelector: static unit => unit.Player);

    // The hex that the army left has another army by now, so it takes the nearest free one.
    // A guard. The test puts an enemy on the free hex behind the ally, and the move ends early without an error.
    // The same guard for a move that can fight. No path of the game attacks from the hex of an ally.
    private protected static void PlayBlocked(MainForm form, StringBuilder report, bool isCombat)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId mover = OtherPlayer(map);
        map.Players.SetDiplomaticRelation(human, otherPlayer: mover, relation: DiplomaticRelation.Alliance);
        ArmyHexSprite army = PlaceArmy(map, player: mover, troop: null);
        (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
        Troop allied = PlaceArmyAt(map, player: human, place: middle).Army.Units[0];
        int stopCount = 0;
        void Block()
        {
            stopCount++;
            _ = PlaceArmyAt(map, player: PlayerId.Independent, place: target);
        }

        map.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysFastBattle);
        MoveArmyTokenEvent move = isCombat ? new CrossingCombatMove() { Holder = map, OnTheWay = Block } : new CrossingMove() { Holder = map, OnTheWay = Block };
        Cross(map, army, move: move, start, middle, target);
        Run(form, count: 200);
        _ = report.AppendLine($"stops {stopCount}, start {Describe(map, location: start)} middle {Describe(map, location: middle)} target {Describe(map, location: target)}, the unit of the ally belongs to {(allied.Owner as Army)?.Player}");
        Assert.Equal(1, actual: stopCount);
        Assert.Equal($"{human}/1/None", actual: Describe(map, location: middle));
        Assert.Equal($"{mover}/1/None", actual: Describe(map, location: start));
        Assert.Equal($"{PlayerId.Independent}/1/None", actual: Describe(map, location: target));
    }

    private protected static PlayerId OtherPlayer(StrategicMap map)
        => Enumerable.Range(1, count: map.Players.Count - 1).Select(static index => PlayerId.FromInt32(index)).First(player => player != map.SeatedPlayer && map.Players[player].Status == PlayerStatus.Playing);

    // The hex of the army and the next two to the east.
    private protected static (MapCoordinate Start, MapCoordinate Middle, MapCoordinate Target) Line(ArmyHexSprite army)
    {
        MapCoordinate start = army.Location;
        return (start, start with { X = (sbyte)(start.X + 1) }, start with { X = (sbyte)(start.X + 2) });
    }

    private protected static ArmyHexSprite PlaceArmyAt(StrategicMap map, PlayerId player, MapCoordinate place)
    {
        ArmyHexSprite army = new(null) { Holder = map };
        army.Army.SetPlayer(player);
        Assert.True(army.Army.AddUnit(NewWalker(map, player)));
        Assert.True(map.PlaceHex(army, place.X, place.Y, mapLevel: place.MapLevel));
        return army;
    }

    private protected static void Cross(StrategicMap map, ArmyHexSprite army, MoveArmyTokenEvent move, MapCoordinate start, MapCoordinate middle, MapCoordinate target, int selection = 255)
        => Cross(map, army, move: move, way: [start, middle, target], selection: selection);

    // The way has the hexes from the start to the target.
    private protected static void Cross(StrategicMap map, ArmyHexSprite army, MoveArmyTokenEvent move, MapCoordinate[] way, int selection = 255)
    {
        // The event refuses a path whose first steps have another price than the map gives them.
        MoveControlSettings settings = new(null) { Holder = map, MovePointsMax = 100 };
        settings.SetupArmy(army, units: SelectionMasks.Read(army.Army.Units, selection));
        settings.Mode |= MoveModes.AI;
        map.MoveControl.ProcessMove(settings);
        MovePath path = [];
        for (int i = way.Length - 1; i >= 0; i--)
        {
            bool isBetween = i > 0 && i < way.Length - 1;
            int moveCost = isBetween ? CountPoints(way[i]) - (i == 1 ? 0 : CountPoints(way[i - 1])) : 0;
            _ = path.Add(new PathStep(Location: way[i], MoveCost: (sbyte)moveCost));
        }

        Assert.True(move.Setup(army, units: SelectionMasks.Read(army.Army.Units, selection), path: path, mode: ArmyMoveModes.None));
        // The player of the army does not have to be the one whose turn it is.
        map.TokenManager.TokenExecutor.AddSystemEvent(move);

        int CountPoints(MapCoordinate place) => settings.GetMovePoints(place.X, place.Y, place.MapLevel);
    }

    // Player, number of units and mode of every army on the hex.
    private protected static string Describe(StrategicMap map, MapCoordinate location)
        => string.Join(" + ", values: ArmiesOn(map, location: location).Select(static sprite => $"{sprite.Army.Player}/{sprite.Army.Units.Count}/{sprite.Army.Mode}"));

    // Something happens when the army stands on the hex in the middle of its way.
    private protected sealed class CrossingMove() : MoveArmyTokenEvent(null)
    {
        public required Action OnTheWay { get; init; }
        public int StopCount { get; private set; }

        public override MoveStatus ProcessMove()
        {
            if (MoveIndex == 1 && StopCount == 0)
            {
                StopCount++;
                OnTheWay();
            }

            return base.ProcessMove();
        }
    }

    // A move that stays between two frames, as every move does while its army walks.
    private protected sealed class WaitingMove(int stopIndex) : MoveArmyTokenEvent(null)
    {
        public bool IsWaiting { get; private set; }

        public override MoveStatus ProcessMove()
        {
            if (MoveIndex == stopIndex)
            {
                IsWaiting = true;
                return MoveStatus.Moving;
            }

            return base.ProcessMove();
        }
    }

    private protected sealed class CrossingCombatMove() : ArmyCombatMoveTokenEvent(null)
    {
        private bool _hasStopped;

        public required Action OnTheWay { get; init; }

        public override MoveStatus ProcessMove()
        {
            if (MoveIndex == 1 && !_hasStopped)
            {
                _hasStopped = true;
                OnTheWay();
            }

            return base.ProcessMove();
        }
    }

    // The army is gone when its move fails. The error of the move leaves, and not one of the cleanup.
    // The quake is over when the game goes on from a save. An older save can have it in the mode of the city.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_sound")]
    private protected static extern ref object? Sound(CombatAbilityRangedTokenEvent tokenEvent);

    // Three spells keep one picture from the first frame of their event to the last. The game drops an event that fails.
    private protected static IEnumerable<ArmyHexSprite> ArmiesOn(StrategicMap map, MapCoordinate location)
    {
        // An army also shows on the hexes next to its own.
        MapField field = map.MapContainer.GetField(location.X, location.Y, location.MapLevel);
        return field.HexSpriteList.OfType<ArmyHexSprite>().Where(army => army.Owner == field).Distinct();
    }

    private protected static void Move(StrategicMap map, ArmyHexSprite army, MoveArmyTokenEvent move, MapCoordinate start, MapCoordinate target, int selection = 255)
    {
        MovePath path = [new PathStep(Location: target, MoveCost: 0), new PathStep(Location: start, MoveCost: 0)];
        Assert.True(move.Setup(army, units: SelectionMasks.Read(army.Army.Units, selection), path: path, mode: ArmyMoveModes.None));
        map.TokenManager.GetTokenControl(army.Army.Player).AddEvent(move);
    }

    // The first target waits while another player of a simultaneous game moves. The altar is free for a second choice
    // in that time, and the storm of the first one runs before the second one ends.
    private protected static void PlayAltar(MainForm form, StringBuilder report, bool clicks)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        (AltarOfIce altar, ArmyHexSprite army, WaitingEvent waiting) = WaitWithATarget(form, report);
        int hitPoints = CountHitPoints(army);
        _ = altar.Target();
        bool isSecondOpen = altar.Targeting;
        waiting.IsDone = true;
        AwaitStorm(form);
        Run(form, count: 3);
        Note(form, report, label: $"storm of the altar runs, second choice open={isSecondOpen}");
        Assert.Equal(1, actual: CountStorms(map));
        if (clicks)
        {
            Click(map, target: army.Location);
        }

        map.TargetSelection.Deactivate();
        RunStorm(form, report, caster: null);
        int hitPointsAfter = CountHitPoints(army);
        Note(form, report, label: $"hit points {hitPoints} to {hitPointsAfter}, mana {map.Players[altar.Player].MagicControl.Mana}, recharged {altar.RechargeDays}");
        Assert.True(hitPointsAfter < hitPoints, userMessage: report.ToString());
        AssertWindowsOpen(form, report);
        _ = altar.Target();
        Assert.True(altar.Targeting);
        map.TargetSelection.Deactivate();
    }

    // The altar has a target, and its event waits for the event of another player.
    private protected static (AltarOfIce Altar, ArmyHexSprite Army, WaitingEvent Waiting) WaitWithATarget(MainForm form, StringBuilder report, bool isCharged = false)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlaySimultaneously(form);
        PlayerId human = map.SeatedPlayer!.Value;
        map.Players[human].MagicControl.SetMana(2_000);
        AltarOfIce altar = PlaceAltar(map);
        map.SynchronizeBegin();
        altar.SetPlayer(human);
        map.SynchronizeEnd();
        while (isCharged && altar.TargetMana() > 0)
        {
            altar.NewDay();
        }

        ArmyHexSprite army = PlaceArmy(map, player: PlayerId.Independent, troop: null, near: altar.Location);
        for (int i = 0; i < 4; i++)
        {
            _ = army.Army.AddUnit(NewWalker(map, player: PlayerId.Independent));
        }

        for (int i = 0; i < army.Army.Units.Count; i++)
        {
            army.Army.Units[i].SetHitPoints(100);
        }

        WaitingEvent waiting = AddWaitingEvent(form);
        _ = altar.Target();
        Click(map, target: army.Location);
        Assert.False(map.TargetSelection.Status.Contains(TargetSelectionStatuses.Activated), userMessage: report.ToString());
        Run(form, count: 2);
        Assert.False(map.TokenManager.PlayerReady(human));
        return (altar, army, waiting);
    }

    // The save is a game with turns. The game goes on with simultaneous turns, as a load of such a game does.
    private protected static void PlaySimultaneously(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId? human = map.SeatedPlayer;
        map.SetupPlayerControl(PlayMode.Simultaneous, connection: PlayerConnectionType.Local);
        ((SimultaneousPlayerControl)map.PlayerControl).ContinueLoadedMap();
        Run(form, count: 5);
        CloseWindows(form);
        Assert.Equal(human, actual: map.SeatedPlayer);
    }

    private protected static WaitingEvent AddWaitingEvent(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId other = Enumerable.Range(1, count: map.Players.Count - 1).Select(static index => PlayerId.FromInt32(index)).First(player => player != map.SeatedPlayer && map.Players[player].Status == PlayerStatus.Playing);
        WaitingEvent waiting = new() { Holder = map };
        map.TokenManager.GetTokenControl(other).AddEvent(waiting);
        Run(form, count: 2);
        Assert.Same(waiting, actual: map.TokenManager.TokenExecutor.ExecutingTokenEvent);
        return waiting;
    }

    private protected static void AwaitStorm(MainForm form)
    {
        for (int i = 0; i < 50 && CountStorms(form.UI.Engine.StrategicMap) == 0; i++)
        {
            Run(form, count: 1);
        }
    }

    // The first visible hex that takes the pad of the altar and has free grass in its range.
    private protected static AltarOfIce PlaceAltar(StrategicMap map)
    {
        AltarOfIce.Resource resource = map.Engine.GamePack.MapObjectResourceList.FindChild<AltarOfIce.Resource>(AltarOfIce.Resource.ClassId)!;
        MapLevel level = map.MapContainer[0];
        (int grassX, int grassY) = FindFreeGrass(map);
        for (int y = 6; y < level.Height - 6; y++)
        {
            for (int x = 6; x < level.Width - 6; x++)
            {
                if (HexGeometry.DeltaHexToRadius(grassX, grassY, x, y) is > 4 and <= 10 && resource.PlaceResourceUser<AltarOfIce>(map, x, y, hexLevel: 0) is { } altar)
                {
                    return altar;
                }
            }
        }

        throw new InvalidOperationException("The map has no place for an altar.");
    }

    private protected static int CountHitPoints(ArmyHexSprite army)
    {
        int sum = 0;
        for (int i = 0; i < (army.ArmyOrNull?.Units.Count ?? 0); i++)
        {
            sum += army.Army.Units[i].GetHitPoints();
        }

        return sum;
    }

    private protected static void Click(StrategicMap map, MapCoordinate target)
    {
        (int x, int y) = HexGeometry.HexToPixel(target.X, target.Y);
        map.CenterViewTo(target.X, target.Y, hexLevel: target.MapLevel);
        int viewX = x + 16 - map.ViewPixelX;
        int viewY = y + 16 - map.ViewPixelY;
        map.Mouse.Move(shift: default, viewX, viewY);
        Assert.Equal((target.X, target.Y), actual: (map.TargetSelection.Target.X, map.TargetSelection.Target.Y));
        map.Mouse.Down(MouseButton.Left, shift: default, viewX, viewY);
    }

    // Reads whether the storm still holds the library that it took at its start.
    private protected static bool HoldsImages(Storm storm) => storm switch
    {
        BlastStorm blastStorm => ImagesOf(blastStorm) is not null,
        LightningStorm lightningStorm => ImagesOf(lightningStorm) is not null,
        _ => false,
    };

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_stormImages")]
    private protected static extern ref readonly CustomImageLibrary? ImagesOf(BlastStorm storm);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_stormImages")]
    private protected static extern ref readonly CustomImageLibrary? ImagesOf(LightningStorm storm);

    private protected static string SaveName(UIContext ui) => FileBoundary.WriteName($"{ui.Engine.StartupDirectory}Save\\Storm676.asg");

    // The load of the file dialog.
    private protected static void Load(UIContext ui, string name)
    {
        (bool Loaded, FileLogRecord? Record) loaded = General.LoadGame(ui.General, name: name);
        Assert.True(loaded.Loaded, userMessage: loaded.Record?.ToString());
        General.StartGame(ui.General);
    }

    private protected static void RunStorm(MainForm form, StringBuilder report, Hero? caster)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        int frame = 0;
        do
        {
            Run(form, count: 1);
            frame++;
        }
        while (frame < 300 && map.TokenManager.TokenExecutor.State.Contains(TokenExecutorStates.Executing));

        Note(form, report, label: $"event over after {frame} frames, caster dead={caster?.HasLeftGame} registered={caster is null || map.UnitControl.FindUnit(caster.UnitId) == caster}");
    }

    private protected sealed class WaitingEvent() : TokenEvent(null)
    {
        public bool IsDone { get; set; }

        public override ExecuteResult Execute(TokenExecutor executor) => IsDone ? ExecuteResult.Done : ExecuteResult.Retry;
    }

    // A move that fails in its second frame.
    private protected sealed class FailingMove() : MoveArmyTokenEvent(null)
    {
        public int FailureCount { get; private set; }
        public ArmyHexSprite? RemovedArmy { get; init; }
        public Exception? Error { get; private set; }

        public override ExecuteResult Execute(TokenExecutor executor)
        {
            try
            {
                return base.Execute(executor);
            }
            catch (Exception error)
            {
                Error = error;
                throw;
            }
        }

        public override MoveStatus ProcessMove()
        {
            FailureCount++;
            RemovedArmy?.Dispose();
            throw new InvalidOperationException("no move");
        }
    }

    // A sprite whose damage fails.
    private protected sealed class FailingTarget() : SingleHexSprite(null), IStormTarget
    {
        public int FailureCount { get; private set; }

        public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
        {
        }

        public override int Level => 26;

        public override int GetShowPriority() => 0;

        void IStormTarget.TakeStorm(StormType storm, int distance, PlayerId? player, MapFieldVisit visit)
        {
            FailureCount++;
            throw new InvalidOperationException("no damage");
        }
    }

    private protected static Hero PlaceCaster(StrategicMap map)
    {
        PlayerId human = map.SeatedPlayer!.Value;
        map.Players[human].MagicControl.CheatEnabled = true;
        Hero hero = new(null) { Holder = map, Player = human, HeroName = "Caster" };
        hero.SetHeroResourceIndex(Enumerable.Range(1, count: 50).First(index => map.Engine.GamePack.HeroResources.ItemOrNull<HeroResource>(index) is not null));
        _ = PlaceArmy(map, player: human, troop: hero);
        hero.SetHitPoints(1);
        return hero;
    }

    private protected static void Cast(StrategicMap map, Hero caster, SpellId spellId, MapCoordinate target)
    {
        StormSpell spell = map.Engine.GamePack.SpellControl.GetSpell<StormSpell>(spellId);
        Assert.True(spell.ExecuteStormSpell(caster, target.X, target.Y, mapLevel: target.MapLevel));
    }

    private protected static int CountStorms(StrategicMap map) => FindStorms(map).Count;

    private protected static HashSet<Storm> FindStorms(StrategicMap map)
    {
        HashSet<Storm> storms = [];
        for (int mapLevel = 0; mapLevel < map.MapContainer.LevelCount; mapLevel++)
        {
            MapLevel level = map.MapContainer[mapLevel];
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    MapField field = level.GetField(x, y);
                    storms.UnionWith(field.HexSpriteList.Take(field.StoredCount).OfType<Storm>());
                }
            }
        }

        return storms;
    }

    private protected static void Note(MainForm form, StringBuilder report, string label)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        IEnumerable<string> open = form.UI.General.Manager.Children.OfType<WindowControl>().Where(static window => window.Visible && window.Modal).Select(static window => $"{window.Owner?.GetType().Name}.{window.Name}");
        _ = report.AppendLine($"{label}: locks={map.AILockCount} storms={CountStorms(map)} queued={map.HasPendingEventLogs} open=[{string.Join(", ", values: open)}]");
    }

    private protected static void QueueWindow(StrategicMap map, Action reported)
    {
        ArmyHexSprite army = PlaceArmy(map, player: map.SeatedPlayer!.Value, troop: null);
        ArmyEventLog log = new(null, holder: map) { ArmyText = "After", Player = army.Army.Player, ArmyIcon = 2 };
        log.ArmyView.Setup(army.Army, units: TroopSelection.All(army.Army));
        log.DamageValues.Add(1);
        log.DamageTypes.Add(7);
        _ = log.Execute(isImmediate: false, trigger: ExecuteTrigger.User, done: _ => reported());
    }

    private protected static void CloseWindows(MainForm form)
    {
        foreach (WindowControl window in form.UI.General.Manager.Children.OfType<WindowControl>().Where(window => window.Visible && window.Modal && window != form.UI.MapWindow.MainWindow).ToList())
        {
            window.Visible = false;
        }

        Run(form, count: 5);
    }

    private protected static void CloseAllWindows(MainForm form)
    {
        for (int i = 0; i < 20 && form.UI.Engine.StrategicMap.HasPendingEventLogs; i++)
        {
            CloseWindows(form);
        }
    }

    // Every window of the queue opens and closes, and the queue has no lock at the end.
    private protected static void AssertWindowsOpen(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Run(form, count: 5);
        CloseAllWindows(form);
        Note(form, report, label: "after the windows so far");
        bool isDone = false;
        QueueWindow(map, reported: () => isDone = true);
        Run(form, count: 5);
        bool isOpen = form.UI.ArmyEventDialog.ArmyEventWindow.Visible;
        CloseWindows(form);
        int frameCount = 0;
        for (; frameCount < 50 && map.AILockCount != 0; frameCount++)
        {
            Run(form, count: 1);
        }

        Note(form, report, label: $"a new window opened={isOpen} done={isDone}, {frameCount} more frames");
        Assert.True(isOpen, userMessage: report.ToString());
        Assert.True(isDone, userMessage: report.ToString());
        Assert.Equal(0, actual: map.AILockCount);
        Assert.Equal(0, actual: CountStorms(map));
    }

    // A new army on free grass, with the given unit or a new unit that walks.
    private protected static ArmyHexSprite PlaceArmy(StrategicMap map, PlayerId player, Troop? troop, MapCoordinate? near = null)
    {
        (int x, int y) = FindFreeGrass(map, near);
        ArmyHexSprite army = new(null) { Holder = map };
        army.Army.SetPlayer(player);
        Assert.True(army.Army.AddUnit(troop ?? NewWalker(map, player)));
        Assert.True(map.PlaceHex(army, x, y, mapLevel: 0));
        return army;
    }

    private protected static Unit NewWalker(StrategicMap map, PlayerId player)
    {
        UnitResourceList resources = map.Engine.GamePack.UnitResources;
        for (int i = 0; i < resources.Count; i++)
        {
            if (resources.GetUnitResourceOrNull(i) is { } resource)
            {
                Unit unit = new(null) { Holder = map, Player = player };
                unit.SetUnitResource(resource);
                if (unit.MoveTypes == MoveTypes.Walking)
                {
                    return unit;
                }
            }
        }

        throw new InvalidOperationException("No unit walks.");
    }

    // A hex of grass that the human sees, with no army or structure on it or next to it.
    private protected static (int X, int Y) FindFreeGrass(StrategicMap map, MapCoordinate? near = null)
    {
        MapLevel level = map.MapContainer[0];
        for (int y = 6; y < level.Height - 6; y++)
        {
            for (int x = 6; x < level.Width - 6; x++)
            {
                bool isFree = !map.FoggedForPlayer(x, y, mapLevel: 0, player: map.SeatedPlayer!.Value) && (near is not { } center || HexGeometry.DeltaHexToRadius(center.X, center.Y, x, y) <= 10);
                for (int hexNumber = 0; isFree && hexNumber < 19; hexNumber++)
                {
                    (int nextX, int nextY) = HexGeometry.CenterHexNumberToHex(x, y, hexNumber: hexNumber);
                    MapField field = level.GetField(nextX, nextY);
                    isFree = field.TryGetTerrain() is TerrainType.Grass && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null;
                }

                if (isFree)
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("The map has no free grass.");
    }

    private protected static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }
}

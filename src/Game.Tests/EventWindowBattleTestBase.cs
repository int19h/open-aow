using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public abstract class EventWindowBattleTestBase(ITestOutputHelper output) : IsolatedGameTestBase(output)
{
    private protected const string ArmyWindow = nameof(ArmyEventDialog);
    private protected const string HeroWindow = nameof(HeroJoinDialog);
    private protected const string MessageWindow = nameof(MessageDialog);
    private protected const string ReceivedWindow = nameof(MessageReceiveDialog);
    private protected const string RelationsWindow = nameof(RelationWindow);
    private protected const string TurnWindow = nameof(NewTurnDialog);
    private protected const string UpgradeWindow = nameof(HeroUpgradeDialog);

    private protected static List<string> OpenWindows(UIContext ui)
        => [.. ui.General.Manager.Children.OfType<WindowControl>().Where(static window => window.Visible && window.Modal).Select(static window => window.Owner!.GetType().Name)];

    private protected static void Note(UIContext ui, string label, StringBuilder report)
    {
        StrategicMap map = ui.Engine.StrategicMap;
        _ = report.AppendLine($"{label}: battle={map.CombatMap is not null} locks={map.AILockCount} queued={map.HasPendingEventLogs} seated={map.SeatedPlayer} current={map.CurrentPlayer} open=[{string.Join(", ", values: OpenWindows(ui))}]");
    }

    private protected static void AssertIdle(UIContext ui)
    {
        Assert.Empty(OpenWindows(ui));
        Assert.False(ui.Engine.StrategicMap.HasPendingEventLogs);
        Assert.Equal(0, ui.Engine.StrategicMap.AILockCount);
    }

    private protected static void Queue(StrategicMap map, EventLog log, string text, List<string> reported)
        => map.TriggerExecuteEventLog(log, isImmediate: false, done: _ => reported.Add(text));

    private protected static void QueueMessage(StrategicMap map, string text, List<string> reported)
    {
        MessageEventLog log = new(null, holder: map);
        _ = log.Message.Add(text);
        Queue(map, log: log, text: text, reported: reported);
    }

    private protected static void QueueDamage(StrategicMap map, string text, List<string> reported)
    {
        Army army = map.Players[map.SeatedPlayer].Armies[0];
        Queue(map, log: NewDamage(map, army: army, text: text), text: text, reported: reported);
    }

    private protected static GameOverEventLog NewDefeat(StrategicMap map, PlayerId player)
    {
        GameOverEventLog log = new(null, holder: map) { Player = player };
        _ = log.Message.Add("defeat");
        return log;
    }

    private protected static PlayerId Computer(StrategicMap map)
        => Enumerable.Range(1, count: map.Players.Count - 1).Select(static index => PlayerId.FromInt32(index)).First(player => map.Players[player].PlayerType is not (PlayerType.Human or PlayerType.Independent or PlayerType.Free) && map.Players[player].Status == PlayerStatus.Playing);

    private protected static (ArmyHexSprite Human, ArmyHexSprite Computer) PlaceEnemies(StrategicMap map, PlayerId? viewer = null)
    {
        PlayerId human = viewer ?? map.SeatedPlayer!.Value;
        PlayerId computer = Computer(map);
        map.Players.SetDiplomaticRelation(human, otherPlayer: computer, relation: DiplomaticRelation.War);
        return PlaceArmies(map, human, computer);
    }

    private protected static void Attack(StrategicMap map, ArmyHexSprite attacker, ArmyHexSprite target, int selection = 1)
    {
        MovePath path = [];
        _ = path.AddMapCoordinate(target.HexX, target.HexY, mapLevel: target.HexLevel);
        _ = path.AddMapCoordinate(attacker.HexX, attacker.HexY, mapLevel: attacker.HexLevel);
        ArmyCombatMoveTokenEvent move = ArmyHexSprite.CreateArmyCombatMoveTokenEvent(attacker, units: SelectionMasks.Read(attacker.Army.Units, selection), path, mode: ArmyMoveModes.None)!;
        Assert.NotNull(move);
        map.TokenManager.GetTokenControl(attacker.Army.Player).AddEvent(move);
    }

    // A computer player attacks a new army of the seated player.
    internal static void StartBattle(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        form.UI.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysTacticalBattle);
        for (int i = 0; i < 50 && map.CombatMap is not null; i++)
        {
            Run(form, count: 1);
        }

        (ArmyHexSprite defender, ArmyHexSprite attacker) = PlaceEnemies(map);
        PlayerId computer = attacker.Army.Player!.Value;
        map.CurrentPlayer = computer;
        map.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(computer));
        Attack(map, attacker: attacker, target: defender);
        WaitForBattle(form, report: report);
    }

    private protected static void WaitForBattle(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        for (int i = 0; i < 200 && map.CombatMap is null; i++)
        {
            Run(form, count: 1);
        }

        Run(form, count: 3);
        Note(form.UI, label: "battle started", report: report);
        Assert.NotNull(map.CombatMap);
    }

    internal static void EndBattle(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.CombatMap!.EndCombat();
        for (int i = 0; i < 50 && map.CombatMap is not null; i++)
        {
            Run(form, count: 1);
        }

        Run(form, count: 10);
        Note(form.UI, label: "battle over", report: report);
        Assert.Null(map.CombatMap);
    }

    private protected static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private protected static ArmyEventLog NewDamage(StrategicMap map, Army army, string text)
    {
        ArmyEventLog log = new(null, holder: map) { ArmyText = text, Player = army.Player, ArmyIcon = 2 };
        log.ArmyView.Setup(army, units: TroopSelection.All(army));
        for (int i = 0; i < army.Units.Count; i++)
        {
            log.DamageValues.Add(1);
            log.DamageTypes.Add(7);
        }

        return log;
    }

    // Two new armies of walking units on free grass that the human sees, beside each other.
    private protected static (ArmyHexSprite Defender, ArmyHexSprite Attacker) PlaceArmies(StrategicMap map, PlayerId human, PlayerId computer)
    {
        MapLevel level = map.MapContainer[0];
        ArmyHexSprite defender = Raise(human);
        ArmyHexSprite attacker = Raise(computer);
        for (int y = 5; y < level.Height - 5; y++)
        {
            for (int x = 5; x < level.Width - 5; x++)
            {
                (int nextX, int nextY) = HexGeometry.CenterHexNumberToHex(x, y, hexNumber: 1);
                if (IsFree(x, y) && IsFree(nextX, nextY) && defender.Army.CanPlace(x, y, mapLevel: 0) && attacker.Army.CanPlace(nextX, nextY, mapLevel: 0))
                {
                    Assert.True(map.PlaceHex(defender, x, y, mapLevel: 0));
                    Assert.True(map.PlaceHex(attacker, nextX, nextY, mapLevel: 0));
                    return (defender, attacker);
                }
            }
        }

        throw new InvalidOperationException("The map has no two free hexes of grass.");

        bool IsFree(int x, int y)
        {
            MapField field = level.GetField(x, y);
            return !map.FoggedForPlayer(x, y, mapLevel: 0, player: human) && field.TryGetTerrain() is TerrainType.Grass && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null;
        }

        ArmyHexSprite Raise(PlayerId player)
        {
            UnitResourceList resources = map.Engine.GamePack.UnitResources;
            for (int i = 0; i < resources.Count; i++)
            {
                if (resources.GetUnitResourceOrNull(i) is not { } resource)
                {
                    continue;
                }

                Unit unit = new(null) { Holder = map, Player = player };
                unit.SetUnitResource(resource);
                if (unit.MoveTypes != MoveTypes.Walking)
                {
                    continue;
                }

                ArmyHexSprite army = new(null) { Holder = map };
                army.Army.SetPlayer(player);
                Assert.True(army.Army.AddUnit(unit));
                unit.MovePoints = unit.Moves;
                return army;
            }

            throw new InvalidOperationException("No unit walks.");
        }
    }
}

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

/// <summary>
/// Issue 670 in the whole game with a display that shows nothing. Battles start while windows of the event queue
/// are open, and a party deserts with the pop-up option on and off. Each test runs in its own process, so the
/// engine stays off the shared fixture.
/// </summary>
public sealed partial class EventWindowBattle670Tests(ITestOutputHelper output) : EventWindowBattleTestBase(output)
{
    [InstalledCreateFact]
    public Task TheEventQueueWaitsForEachBattleAndKeepsItsOrder() => RunAlone(PlayBattles);

    [InstalledCreateFact]
    public Task AnExitQuestionOutlivesABattleAndClosesAsCancel() => RunAlone(PlayExitQuestion);

    [InstalledCreateFact]
    public Task AnOfferThatWaitedOpensOnlyWhileItIsValid() => RunAlone(PlayOffers);

    [InstalledCreateFact]
    public Task InHotSeatTheTurnContinuesBeforeTheWaitingEvents() => RunAlone(PlayHotSeat);

    [InstalledCreateFact]
    public Task ASimultaneousGameAndTheEndOfAPlayerKeepTheOrder() => RunAlone(PlaySimultaneous);

    [InstalledCreateFact]
    public Task AMapThatClosesDuringABattleOpensNoWaitingEvent() => RunAlone(PlayClose);

    [InstalledCreateFact]
    public Task TheEmulationKeepsTheQueueRunning() => RunAlone(PlayEmulation);

    [InstalledCreateFact]
    public Task TheRebellionOptionDecidesTheDesertionWindow() => RunAlone(PlayDesertion);

    private static void PlayDesertion(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        (bool RequestsCombatType, bool IsOn)[] cases = [(false, false), (false, true), (true, false), (true, true)];
        foreach ((bool requestsCombatType, bool isOn) in cases)
        {
            map.RequestCombatType = requestsCombatType;
            WindowPopupEvents events = ui.Engine.Registry.ReadClassicWindowPopupEvents();
            ui.Engine.Registry.WriteClassicWindowPopupEvents(isOn ? events | WindowPopupEvents.Rebellion : events & ~WindowPopupEvents.Rebellion);
            (ArmyHexSprite army, _) = PlaceArmies(map, human, computer: PlayerId.Independent);

            // A party deserts inside the start of a turn, where the map is synchronized.
            map.SynchronizeBegin();
            try
            {
                army.Army.Desert(TroopSelection.Of(army.Army.Units, selected: [army.Army.Units[0]]));
            }
            finally
            {
                map.SynchronizeEnd();
            }

            Run(form, count: 5);
            EventLogbook book = map.Players[human].EventLogbook;
            ArmyInfoEventLog filed = Enumerable.Range(0, count: book.Count).Select(index => book[index]).OfType<ArmyInfoEventLog>().Last();
            bool isOpen = ui.ArmyInfoDialog.Window.Visible;
            _ = report.AppendLine($"hot seat={requestsCombatType} option={isOn} triggers={filed.Triggers} window={isOpen}");
            Assert.Equal(isOn, actual: isOpen);
            ui.ArmyInfoDialog.Window.Visible = false;
            Run(form, count: 5);

            // The start of the next turn in hot seat replays the logbook.
            Assert.Equal(requestsCombatType && isOn, actual: filed.Execute(isImmediate: false, trigger: ExecuteTrigger.NewTurn, done: null));
            Run(form, count: 5);
            ui.ArmyInfoDialog.Window.Visible = false;
            Run(form, count: 5);

            // A click in the logbook opens the window in every case.
            Assert.True(filed.Execute(isImmediate: false, trigger: ExecuteTrigger.User, done: null));
            Run(form, count: 5);
            Assert.True(ui.ArmyInfoDialog.Window.Visible);
            ui.ArmyInfoDialog.Window.Visible = false;
            Run(form, count: 5);
        }
    }

    private static void PlayBattles(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        List<string> reported = [];
        QueueDamage(map, text: "First", reported: reported);
        QueueMessage(map, text: "Second", reported: reported);
        Run(form, count: 5);
        Assert.Equal([ArmyWindow], OpenWindows(ui));

        StartBattle(form, report: report);
        QueueDamage(map, text: "Third", reported: reported);
        Run(form, count: 10);
        Note(ui, label: "battle", report: report);
        Assert.Empty(OpenWindows(ui));
        Assert.Empty(reported);

        // A lost connection ends the game, so it opens over the battle.
        PlayerConnectionEventLog lost = new(null, holder: map);
        lost.Setup(null, reason: PlayerConnectionEventLog.PlayerConnectionReason.Lost);
        Queue(map, log: lost, text: "Over the battle", reported: reported);
        Run(form, count: 5);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.Window.Visible = false;
        Run(form, count: 5);
        Assert.Empty(OpenWindows(ui));
        Assert.Equal(["Over the battle"], reported);

        ui.General.CombatUnit = new TacticalBattleUnitHexSprite(null) { Holder = ui.Engine };
        EndBattle(form, report: report);
        Assert.Null(ui.General.CombatUnit);
        Assert.Equal([ArmyWindow], OpenWindows(ui));

        // The window that came back is closed by the next battle too.
        StartBattle(form, report: report);
        Assert.Empty(OpenWindows(ui));
        EndBattle(form, report: report);
        Assert.Equal([ArmyWindow], OpenWindows(ui));
        Assert.Equal(["Over the battle"], reported);

        // Battles that follow each other at once leave no frame for a window between them.
        StartBattle(form, report: report);
        map.CombatMap!.EndCombat();
        StartBattle(form, report: report);
        EndBattle(form, report: report);
        Assert.Equal([ArmyWindow], OpenWindows(ui));

        ui.ArmyEventDialog.ArmyEventWindow.Visible = false;
        Run(form, count: 5);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.OKBtnClick();
        Run(form, count: 5);
        Assert.Equal([ArmyWindow], OpenWindows(ui));
        ui.ArmyEventDialog.ArmyEventWindow.Visible = false;
        Run(form, count: 5);
        Assert.Equal(["Over the battle", "First", "Second", "Third"], reported);
        AssertIdle(ui);

        // A new-turn window counts as closed when the battle starts, because its callback seats the player.
        NewTurnEventLog turn = new(null, holder: map) { TurnPlayer = map.SeatedPlayer, Mode = NewTurnEventLogMode.Dialog, DialogStyle = NewTurnEventLogDialogStyles.Closeable, Text = "turn" };
        Queue(map, log: turn, text: "Turn", reported: reported);
        Run(form, count: 5);
        Assert.Equal([TurnWindow], OpenWindows(ui));
        StartBattle(form, report: report);
        Assert.Equal("Turn", reported[^1]);
        EndBattle(form, report: report);
        AssertIdle(ui);

        // The tutorial text about tactical combat belongs to the battle.
        map.TextControl.New().Id = 53;
        _ = map.TextControl.FindId(53)!.Text.Add("Tactical Combat");
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.GameType))!.SetValue(map, value: GameType.Tutorial);
        QueueMessage(map, text: "Tutorial", reported: reported);
        Run(form, count: 5);
        StartBattle(form, report: report);
        Run(form, count: 5);
        Assert.True(ui.TutorialWindow.Window.Visible);
        Assert.False(ui.MessageDialog.Window.Visible);
        ui.TutorialWindow.CloseClick();
        EndBattle(form, report: report);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.OKBtnClick();
        Run(form, count: 5);
        Assert.Equal("Tutorial", reported[^1]);
        AssertIdle(ui);
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.GameType))!.SetValue(map, value: GameType.Custom);

        // A fast battle has no map of its own and holds nothing.
        QueueDamage(map, text: "Fast", reported: reported);
        Run(form, count: 5);
        ui.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysFastBattle);
        (ArmyHexSprite defender, ArmyHexSprite attacker) = PlaceEnemies(map);
        Attack(map, attacker: attacker, target: defender);
        Run(form, count: 40);
        Assert.Null(map.CombatMap);
        Assert.Equal("Tutorial", reported[^1]);
        Assert.Contains(ArmyWindow, collection: OpenWindows(ui));
    }

    private static void PlayExitQuestion(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        map.SetModified();
        List<bool> answers = [];
        map.ExitGame(ExitGameMode.Load, done: (_, exited) => answers.Add(exited));
        Run(form, count: 5);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        StartBattle(form, report: report);
        Assert.Empty(answers);
        EndBattle(form, report: report);

        // The question is back and still works.
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.CancelBtnClick();
        Run(form, count: 5);
        Assert.Equal([false], answers);
        AssertExitsAsk();

        // Anything else that closes the question counts as Cancel.
        map.ExitGame(ExitGameMode.Load, done: (_, exited) => answers.Add(exited));
        Run(form, count: 5);
        ui.General.HideWindows();
        Run(form, count: 5);
        ui.General.ShowWindows();
        Assert.Equal([false, false], answers);
        AssertExitsAsk();

        // The question of a network game clears its callback for every answer too.
        map.ExitGame(ExitGameMode.Load, done: (_, exited) => answers.Add(exited));
        MessageEventLog unanswered = new(null, holder: map);
        map.PlayerControl.ExitNetworkGameCallback(unanswered);
        Assert.Equal([false, false, false], answers);

        void AssertExitsAsk()
        {
            for (int round = 0; round < 2; round++)
            {
                AssertAsks(() => map.ExitGame(ExitGameMode.Load, done: ui.FileDialogWindow.ExitForLoad));
                AssertAsks(() => map.ExitGame(ExitGameMode.Terminate, done: null));
                AssertAsks(() => Assert.False(form.CloseRequested()));
            }
        }

        void AssertAsks(Action exit)
        {
            exit();
            Run(form, count: 5);
            Assert.Equal([MessageWindow], OpenWindows(ui));
            ui.MessageDialog.CancelBtnClick();
            Run(form, count: 5);
            AssertIdle(ui);
            Assert.False(map.ExitPending);
        }
    }

    private static void PlayOffers(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId other = Computer(map);
        Player player = map.Players[human];
        List<string> reported = [];

        // A hero offer spends nothing while it waits, and it is gone when another player hired the hero.
        for (int i = 0; i < 60 && !ui.HeroJoinDialog.Window.Visible; i++)
        {
            map.SynchronizeBegin();
            try
            {
                player.MakeHeroEmerge(Player.HeroEmergeMode.Normal);
            }
            finally
            {
                map.SynchronizeEnd();
            }

            Run(form, count: 3);
        }

        Assert.True(ui.HeroJoinDialog.Window.Visible, userMessage: report.ToString());
        int gems = player.Gems;
        QueueMessage(map, text: "After the offer", reported: reported);
        StartBattle(form, report: report);
        EndBattle(form, report: report);
        Assert.Equal([HeroWindow], OpenWindows(ui));
        Assert.Equal(gems, actual: player.Gems);
        HeroEmergeEventLog emerged = Enumerable.Range(0, count: player.EventLogbook.Count).Select(index => player.EventLogbook[index]).OfType<HeroEmergeEventLog>().Last();
        Hero offered = map.UnitControl.FindUnitInPlay<Hero>(emerged.UnitId)!;
        StartBattle(form, report: report);
        offered.Player = other;
        EndBattle(form, report: report);
        offered.Player = PlayerId.Independent;
        Assert.Equal([MessageWindow], OpenWindows(ui));
        Assert.Empty(reported);
        ui.MessageDialog.OKBtnClick();
        Run(form, count: 5);
        Assert.Equal(["After the offer"], reported);
        AssertIdle(ui);

        // An upgrade opens again until the hero has it.
        Hero hero = map.UnitControl.Units.OfType<Hero>().First(unit => unit.Player == human && unit.ArmyOwner is not null);
        AssertReopensUntil("Upgrade", window: UpgradeWindow, make: NewUpgrade, end: () => hero.UpgradePending = false, restore: static () => { });

        // A proposal waits for the answer until its sender leaves the game.
        Player sender = map.Players[other];
        PlayerStatus status = sender.Status;
        AssertReopensUntil("Peace", window: RelationsWindow, make: NewPeaceOffer, end: () => sender.Status = PlayerStatus.Terminated, restore: () => sender.Status = status);

        // "X is defeated" reports something that stays true.
        Queue(map, log: NewDefeat(map, player: other), text: "Defeat", reported: reported);
        Run(form, count: 5);
        Assert.Equal([ReceivedWindow], OpenWindows(ui));
        StartBattle(form, report: report);
        EndBattle(form, report: report);
        Assert.Equal([ReceivedWindow], OpenWindows(ui));
        ui.MessageReceiveDialog.CloseClick();
        Run(form, count: 5);
        Assert.Equal("Defeat", reported[^1]);
        AssertIdle(ui);

        EventLog NewUpgrade()
        {
            hero.UpgradePending = true;
            return new HeroUpgradeEventLog(null, holder: map) { Player = human, UnitId = hero.UnitId, OldLevel = hero.GetLevel() - 1, NewLevel = hero.GetLevel(), UpgradeDay = map.Day };
        }

        EventLog NewPeaceOffer()
        {
            DiplomaticAction action = new(null) { Holder = map, Source = other, Target = human, Day = map.Day, Proposal = new OfferPeace() };
            return action.CreateEventLog();
        }

        void AssertReopensUntil(string text, string window, Func<EventLog> make, Action end, Action restore)
        {
            int count = reported.Count;
            Queue(map, log: make(), text: text, reported: reported);
            Run(form, count: 5);
            Assert.Equal([window], OpenWindows(ui));
            StartBattle(form, report: report);
            EndBattle(form, report: report);
            Assert.Equal([window], OpenWindows(ui));
            Assert.Equal(count, actual: reported.Count);
            StartBattle(form, report: report);
            end();
            EndBattle(form, report: report);
            restore();
            Assert.Equal(count + 1, actual: reported.Count);
            Assert.Equal(text, actual: reported[^1]);
            AssertIdle(ui);
        }
    }

    private static void PlayHotSeat(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        map.RequestCombatType = true;
        foreach (PlayerConnectionType connection in new[] { PlayerConnectionType.Local, PlayerConnectionType.Email })
        {
            // The attack of the seated player.
            map.ConnectionType = connection;
            _ = report.AppendLine($"connection={connection}");
            List<string> reported = [];
            QueueDamage(map, text: "First", reported: reported);
            QueueMessage(map, text: "Second", reported: reported);
            Run(form, count: 5);
            ui.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysTacticalBattle);
            (ArmyHexSprite defender, ArmyHexSprite attacker) = PlaceEnemies(map);
            Attack(map, attacker: defender, target: attacker);
            WaitForBattle(form, report: report);
            QueueMessage(map, text: "Third", reported: reported);
            EndBattle(form, report: report);
            Assert.Equal([TurnWindow], OpenWindows(ui));
            Assert.Null(map.SeatedPlayer);
            Assert.Empty(reported);
            ui.NewTurnDialog.Window.Visible = false;
            Run(form, count: 5);
            Assert.Equal(human, actual: map.SeatedPlayer);
            Assert.Equal([ArmyWindow], OpenWindows(ui));
            ui.ArmyEventDialog.ArmyEventWindow.Visible = false;
            Run(form, count: 5);
            ui.MessageDialog.OKBtnClick();
            Run(form, count: 5);
            ui.MessageDialog.OKBtnClick();
            Run(form, count: 5);
            Assert.Equal(["First", "Second", "Third"], reported);
            AssertIdle(ui);
        }

        // The attack of a computer player seats the defender for the battle only. An event of the battle is
        // complete at its end, and the logbook shows it at the start of the defender's next turn.
        map.ConnectionType = PlayerConnectionType.Local;
        PlayerId computer = Computer(map);
        map.CurrentPlayer = computer;
        map.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(computer));
        map.SetSeatedPlayer(null);
        Run(form, count: 5);
        (ArmyHexSprite attacked, ArmyHexSprite enemy) = PlaceEnemies(map, viewer: human);
        Attack(map, attacker: enemy, target: attacked);
        for (int i = 0; i < 100 && !ui.NewTurnDialog.Window.Visible; i++)
        {
            Run(form, count: 1);
        }

        Run(form, count: 3);
        Note(ui, label: "attacked", report: report);
        ui.NewTurnDialog.Window.Visible = false;
        WaitForBattle(form, report: report);
        Assert.Equal(human, actual: map.SeatedPlayer);
        List<string> seen = [];
        ArmyEventLog damage = NewDamage(map, army: map.Players[human].Armies[0], text: "Damage");
        map.SynchronizeBegin();
        try
        {
            map.Players[human].EventLogbook.AddEvent(damage);
        }
        finally
        {
            map.SynchronizeEnd();
        }

        Queue(map, log: damage, text: "Damage", reported: seen);
        EndBattle(form, report: report);
        Assert.Null(map.SeatedPlayer);
        Assert.Equal(["Damage"], seen);
        Assert.False(ui.ArmyEventDialog.ArmyEventWindow.Visible);
        Assert.False(map.HasPendingEventLogs);
        Assert.Equal(0, map.AILockCount);
        map.SetSeatedPlayer(human);
        Assert.True(damage.Execute(isImmediate: false, trigger: ExecuteTrigger.NewTurn, done: null));
        Run(form, count: 5);
        Assert.True(ui.ArmyEventDialog.ArmyEventWindow.Visible);
    }

    private static void PlaySimultaneous(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId other = Computer(map);
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.PlayMode))!.SetValue(map, value: PlayMode.Simultaneous);
        List<string> reported = [];
        QueueDamage(map, text: "First", reported: reported);
        QueueMessage(map, text: "Second", reported: reported);
        Run(form, count: 5);
        StartBattle(form, report: report);

        // A leader falls: the report joins the queue at the end of the battle, behind the events that wait.
        map.CombatMapDestroyed += FallOnce;
        EndBattle(form, report: report);
        Assert.Equal([ArmyWindow], OpenWindows(ui));
        ui.ArmyEventDialog.ArmyEventWindow.Visible = false;
        Run(form, count: 5);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.OKBtnClick();
        Run(form, count: 5);
        Assert.Equal(["First", "Second"], reported);
        Assert.Equal([ReceivedWindow], OpenWindows(ui));
        ui.MessageReceiveDialog.CloseClick();
        Run(form, count: 5);
        AssertIdle(ui);

        void FallOnce(object? sender, EventArgs arguments)
        {
            map.CombatMapDestroyed -= FallOnce;
            GameOverEventLog log = NewDefeat(map, player: other);
            map.ExecuteGameOverEvent(log);
        }
    }

    private static void PlayClose(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;

        // Hot seat, where the end of a battle also asks for the player whose turn continues.
        map.RequestCombatType = true;
        ui.Engine.Registry.WriteCombatResolveMode(GameSettings.CombatResolveMode.AlwaysTacticalBattle);
        List<string> reported = [];
        QueueDamage(map, text: "First", reported: reported);
        QueueMessage(map, text: "Second", reported: reported);
        Run(form, count: 5);
        (ArmyHexSprite defender, ArmyHexSprite attacker) = PlaceEnemies(map);
        Attack(map, attacker: defender, target: attacker);
        WaitForBattle(form, report: report);
        Run(form, count: 5);
        int executed = 0;
        map.ExecutingEventLog += (_, _) => executed++;
        ui.General.ReturnToTitle();
        Run(form, count: 10);
        Assert.Null(ui.Engine.StrategicMapOrNull);
        Assert.Equal(0, executed);
        Assert.Empty(reported);
        Assert.DoesNotContain(ArmyWindow, collection: OpenWindows(ui));
        Assert.DoesNotContain(MessageWindow, collection: OpenWindows(ui));
        Assert.DoesNotContain(TurnWindow, collection: OpenWindows(ui));
    }

    // The original reports the first window done when the battle hides it and opens the next one over the battle.
    private static void PlayEmulation(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Environment.SetEnvironmentVariable(GateSwitches.EmulateOriginalBugsVariable, value: "1");
        GateSwitches.Enter(nameof(EventWindowBattle670Tests), arguments: []);
        List<string> reported = [];
        QueueDamage(map, text: "First", reported: reported);
        QueueMessage(map, text: "Second", reported: reported);
        Run(form, count: 5);
        StartBattle(form, report: report);
        Run(form, count: 5);
        Assert.Equal(["First"], reported);
        Assert.Equal([MessageWindow], OpenWindows(ui));
        ui.MessageDialog.OKBtnClick();
        Run(form, count: 5);
        EndBattle(form, report: report);
        Assert.Equal(["First", "Second"], reported);
        AssertIdle(ui);
    }
}

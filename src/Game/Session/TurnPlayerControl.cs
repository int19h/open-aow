// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Audio;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Session;

public partial class TurnPlayerControl(CustomNode? owner) : PlayerControl(owner)
{
    public new const int ClassId = 131_664;

    // PlayerC.PAS:589
    public override void NewTurn(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        // A step that fails gives the count back and draws the map again (deviations.md section 271).
        using (strategicMap.LockMapChangedEventUntilRedraw())
        {
            StartTurn(player);
        }

        AnnounceTurn(player);
    }

    // The steps of NewTurn that change the map without a redraw.
    private void StartTurn(PlayerId? player)
    {
        Step(player, name: "token control", step: () => Engine.StrategicMap.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(player)), location: nameof(StartTurn));
        Step(player, name: "turn notice", step: () => ShowTurnNotice(player), location: nameof(StartTurn));
        base.NewTurn(player);
        StrategicMap playersStrategicMap = Engine.StrategicMap;
        if (playersStrategicMap.Players.GetPlayers(player).PlayerType == PlayerType.Human && playersStrategicMap.ConnectionType != PlayerConnectionType.Email && Engine.Registry.GetAutoSave())
        {
            AutoSave();
        }
    }

    private void ShowTurnNotice(PlayerId? player)
    {
        NewTurnEventLog log;
        StrategicMap engineStrategicMap = Engine.StrategicMap;
        if (engineStrategicMap.RequestCombatType)
        {
            if (engineStrategicMap.SeatedPlayer is not null)
            {
                engineStrategicMap.SetSeatedPlayer(null);
            }

            StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
            if (getPlayersStrategicMap.Players.GetPlayers(player).PlayerType == PlayerType.Human)
            {
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = getPlayersStrategicMap.CurrentPlayer,
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                    Text = AbilityRules.TranslateResourceString(Engine, text: s_itsYourTurnText),
                };
                Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: ShowNewTurnCallback);
            }
            else
            {
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = Engine.StrategicMap.CurrentPlayer,
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.None,
                };
                if (player == PlayerId.Independent)
                {
                    log.Text = AbilityRules.TranslateResourceString(Engine, text: GameText.IndependentsAreMovingText);
                }
                else
                {
                    string name = Engine.StrategicMap.Players.GetPlayers(player).GetName();
                    log.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.PlayerIsMovingFormat), arguments: [name]);
                }

                Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: true, done: null);
            }
        }
        else
        {
            StrategicMap resetTurnTimerStrategicMap = Engine.StrategicMap;
            if (resetTurnTimerStrategicMap.Players.GetPlayers(player).PlayerType == PlayerType.Human && player == resetTurnTimerStrategicMap.SeatedPlayer)
            {
                if (resetTurnTimerStrategicMap.GameType != GameType.Tutorial || resetTurnTimerStrategicMap.Day != 1)
                {
                    resetTurnTimerStrategicMap.ResetTurnTimer();
                    resetTurnTimerStrategicMap.EnableTurnTimer();
                    resetTurnTimerStrategicMap.ResetSeatedPlayerView();
                    log = new NewTurnEventLog(null, holder: CreationHolder())
                    {
                        TurnPlayer = player,
                        Mode = NewTurnEventLogMode.Dialog,
                        DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                        Text = AbilityRules.TranslateResourceString(Engine, text: s_itsYourTurnText),
                    };
                    Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: null);
                    ReplayLogbook();
                }
                else
                {
                    Engine.StrategicMap.TutorialControl.ShowMessage(50, immediate: false, onceOnly: true);
                }
            }
        }
    }

    // The steps of NewTurn after the redraw.
    private void AnnounceTurn(PlayerId? player)
    {
        StrategicMap activatePlayerStrategicMap = Engine.StrategicMap;
        if (activatePlayerStrategicMap.Players.GetPlayers(player).PlayerType != PlayerType.Human)
        {
            _ = activatePlayerStrategicMap.AIExecutor.ActivatePlayer(player);
            if (player == PlayerId.Independent)
            {
                string independents = AbilityRules.TranslateResourceString(Engine, text: GameText.IndependentsText);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_areMovingFormat), arguments: [independents]);
                Engine.StrategicMap.ShowMessage(format);
            }
            else
            {
                Player? turnPlayer = Engine.StrategicMap.Players.GetPlayers(player);
                string raceNamesPlural = AbilityRules.TranslateResourceString(Engine, text: GameTables.RaceNamesPluralTexts[turnPlayer.RequiredRace]);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_areMovingFormat), arguments: [raceNamesPlural]);
                Engine.StrategicMap.ShowMessage(format);
            }
        }
        else
        {
            // A driven human keeps the new-turn sound and the day-one book. The executor call is
            // the one a CPU seat gets above.
            if (Engine.Hooks.DriveHumanSeats)
            {
                _ = Engine.StrategicMap.AIExecutor.ActivatePlayer(player);
            }

            _ = AudioPlayback.PlaySample("SFX\\EVENTS\\NEWTURN.WAV");
            StrategicMap triggerExecuteEventLogStrategicMap = Engine.StrategicMap;
            if (triggerExecuteEventLogStrategicMap.Day == 1 && (triggerExecuteEventLogStrategicMap.RequestCombatType || player == triggerExecuteEventLogStrategicMap.SeatedPlayer))
            {
                if (triggerExecuteEventLogStrategicMap.GameType is GameType.Custom or GameType.Tutorial)
                {
                    ShowBookEventLog bookLog = new(null, holder: CreationHolder());
                    triggerExecuteEventLogStrategicMap.TriggerExecuteEventLog(bookLog, isImmediate: false, done: null);
                }

                StrategicMap listResearchSpellsStrategicMap = Engine.StrategicMap;
                if (listResearchSpellsStrategicMap.Players.GetPlayers(player).MagicControl.ResearchSpellId is null)
                {
                    SpellList spells = new();
                    listResearchSpellsStrategicMap.Players.GetPlayers(player).MagicControl.ListResearchSpells(spells, spellTypes: SpellTypes.Combat | SpellTypes.Unit | SpellTypes.Global);
                    if (spells.Count > 0)
                    {
                        PlayerMagicEventLog magicLog = new(null, holder: CreationHolder()) { Mode = PlayerMagicEventLog.EventMode.StartResearch };
                        Engine.StrategicMap.TriggerExecuteEventLog(magicLog, isImmediate: false, done: null);
                    }
                }

                Engine.StrategicMap.TutorialControl.ShowMessage(52, immediate: false, onceOnly: true);
            }
        }
    }

    // PlayerC.PAS:875
    public override void ValidateTurnTiming()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.TurnTimerEnabled)
        {
            if (strategicMap.CurrentPlayer == strategicMap.SeatedPlayer)
            {
                if (strategicMap.TurnTimeLeft <= 0)
                {
                    if (strategicMap.Players.GetPlayers(strategicMap.SeatedPlayer).GameOverStatus == GameOverStatus.None && !strategicMap.Players.GetPlayers(strategicMap.SeatedPlayer).SingleProcessCycle)
                    {
                        if (strategicMap.TokenManager.PlayerReady(strategicMap.SeatedPlayer))
                        {
                            _ = AbilityRules.EndPlayerTurn(strategicMap.SeatedPlayer, engine: Engine);
                        }
                    }
                }
            }
        }
    }

    // PlayerC.PAS:569
    public override void Setup()
    {
        base.Setup();
        Engine.StrategicMap.TokenManager.TokenExecutor.HoldTokenControl = true;
    }

    // PlayerC.PAS:766
    public override void StartNewMap()
    {
        base.StartNewMap();
        DefaultStartMap();
        NewDay();
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.RequestCombatType)
        {
            SeatFirstLocalHuman();
            Engine.StrategicMap.ResetSeatedPlayerView();
        }

        // A turn order that holds only the independent slot reads the stored default here, as TByteList.Get does.
        StrategicMap turnOrderStrategicMap = Engine.StrategicMap;
        NewTurn(turnOrderStrategicMap.TurnOrder.ItemOrDefault(1, defaultValue: turnOrderStrategicMap.TurnOrderDefault));
    }

    // PlayerC.PAS:835
    public override void StartLoadedMap()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!IsEmpty(strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).Settings))
        {
            ValidatePassword(strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).Settings);
        }
        else
        {
            ContinueLoadedMap();
        }
    }

    // PlayerC.PAS:832
    public override void PasswordValidated() => ContinueLoadedMap();

    // PlayerC.PAS:854
    public override void SetPlayerGameOverStatus(PlayerId? player, GameOverStatus status)
    {
        base.SetPlayerGameOverStatus(player, status);
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.RequestCombatType || strategicMap.Players.GetPlayers(player).PlayerType != PlayerType.Human)
        {
            strategicMap.Players.GetPlayers(player).Status = PlayerStatus.Terminated;
            strategicMap.Players.Update();
            strategicMap.TriggerPlayerTerminatedEvent(player);
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.CurrentPlayer == player && engineStrategicMap.Players.GetPlayers(player).IsLocal)
            {
                _ = AbilityRules.EndPlayerTurn(engineStrategicMap.CurrentPlayer, engine: Engine);
            }

            StrategicMap triggerGameTerminatedEventStrategicMap = Engine.StrategicMap;
            if (triggerGameTerminatedEventStrategicMap.Players.LocalHumanPlayers.Count == 0)
            {
                triggerGameTerminatedEventStrategicMap.TriggerGameTerminatedEvent();
            }
        }
    }

    // PlayerC.PAS:868
    public override void GameOver(PlayerId? player, GameOverStatus status)
    {
        using (Engine.StrategicMap.LockGameOverEvent())
        {
            base.GameOver(player, status);
        }
    }

    // PlayerC.PAS:842
    // A second report of the same player does nothing. The original ends the turn of whoever plays then
    // (docs/specs/deviations.md section 240).
    public override void GameOverEventHandled(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.RequestCombatType && (GateSwitches.EmulateOriginalBugs || strategicMap.Players.GetPlayers(player).Status != PlayerStatus.Terminated))
        {
            strategicMap.Players.GetPlayers(player).Status = PlayerStatus.Terminated;
            strategicMap.Players.Update();
            strategicMap.TriggerPlayerTerminatedEvent(player);
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.Players.LocalHumanPlayers.Count == 0)
            {
                engineStrategicMap.TriggerGameTerminatedEvent();
            }
            else
            {
                _ = AbilityRules.EndPlayerTurn(Engine.StrategicMap.CurrentPlayer, engine: Engine);
            }
        }
    }

    // PlayerC.PAS:715
    public override void EndTurn(PlayerId? player)
    {
        base.EndTurn(player);
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.CancelCombatRequestOf(player);
        if (player == strategicMap.SeatedPlayer)
        {
            strategicMap.ZeroTurnTimer();
            if (strategicMap.Players.GetPlayers(player).Status == PlayerStatus.Playing)
            {
                strategicMap.ClearExecuteEventLogBuffer();
            }

            Engine.StrategicMap.Selection.UnselectLocation();
        }

        StrategicMap engineStrategicMap = Engine.StrategicMap;
        if (player == engineStrategicMap.CurrentPlayer)
        {
            if (Engine.Hooks.HandSeatToAI(engineStrategicMap.Players.GetPlayers(player).PlayerType))
            {
                engineStrategicMap.AIExecutor.DeactivatePlayer(player);
            }

            EndTurnEventLog log = new(null, holder: CreationHolder());
            StrategicMap addEventStrategicMap = Engine.StrategicMap;
            EventLogbook logbook = addEventStrategicMap.Players.GetPlayers(addEventStrategicMap.CurrentPlayer).EventLogbook;
            logbook.AddEvent(log);
            StrategicMap indexOfStrategicMap = Engine.StrategicMap;
            int index = indexOfStrategicMap.CurrentPlayer is PlayerId current ? indexOfStrategicMap.TurnOrder.IndexOf(current) : -1;
            bool found = false;
            while (!found)
            {
                index += 1;
                if (index == Engine.StrategicMap.TurnOrder.Count)
                {
                    NewDay();
                    index = 0;
                }

                StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
                // An empty turn order wraps to index 0 and reads the stored default, as TByteList.Get does. The count test below covers the same case.
                PlayerId nextPlayer = getPlayersStrategicMap.TurnOrder.ItemOrDefault(index, defaultValue: getPlayersStrategicMap.TurnOrderDefault);
                found = getPlayersStrategicMap.Players.GetPlayers(nextPlayer).Status == PlayerStatus.Playing;
                if (!found)
                {
                    base.NewTurn(nextPlayer);
                    base.EndTurn(nextPlayer);
                }
            }

            StrategicMap newTurnStrategicMap = Engine.StrategicMap;
            if (newTurnStrategicMap.TurnOrder.Count != 0)
            {
                NewTurn(newTurnStrategicMap.TurnOrder[index]);
            }
            else
            {
                NewTurn(PlayerId.Independent);
            }
        }
    }

    // PlayerC.PAS:693
    public override void SetSeatedPlayer(PlayerId? player)
    {
        using HeldLock mapChangedLock = Engine.StrategicMap.LockMapChangedEventUntilRedraw();
        base.SetSeatedPlayer(player);
    }

    // PlayerC.PAS:779
    public virtual void ContinueLoadedMap()
    {
        DefaultStartMap();
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(strategicMap.CurrentPlayer));
        NewTurnEventLog log;
        StrategicMap engineStrategicMap = Engine.StrategicMap;
        if (engineStrategicMap.RequestCombatType)
        {
            engineStrategicMap.SetSeatedPlayer(null);
            StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
            if (getPlayersStrategicMap.Players.GetPlayers(getPlayersStrategicMap.CurrentPlayer).PlayerType == PlayerType.Human)
            {
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = getPlayersStrategicMap.CurrentPlayer,
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                    Text = AbilityRules.TranslateResourceString(Engine, text: GameText.YourTurnContinuesText),
                };
                Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: StartGameCallback);
            }
            else
            {
                StrategicMap currentPlayerStrategicMap = Engine.StrategicMap;
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = currentPlayerStrategicMap.CurrentPlayer,
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.None,
                };
                if (currentPlayerStrategicMap.CurrentPlayer == PlayerId.Independent)
                {
                    log.Text = AbilityRules.TranslateResourceString(Engine, text: GameText.IndependentsAreMovingText);
                }
                else
                {
                    StrategicMap getNameStrategicMap = Engine.StrategicMap;
                    string name = getNameStrategicMap.Players.GetPlayers(getNameStrategicMap.CurrentPlayer).GetName();
                    log.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.PlayerIsMovingFormat), arguments: [name]);
                }

                Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: true, done: null);
            }
        }
        else
        {
            SeatFirstLocalHuman();
            // The seat is final here. Activation left the constructor seat's fog.
            Engine.StrategicMap.RebuildSeatedFog();
            Engine.StrategicMap.ResetSeatedPlayerView();
            StrategicMap playersStrategicMap = Engine.StrategicMap;
            if (playersStrategicMap.Players.GetPlayers(playersStrategicMap.CurrentPlayer).PlayerType == PlayerType.Human && playersStrategicMap.CurrentPlayer == playersStrategicMap.SeatedPlayer)
            {
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = playersStrategicMap.SeatedPlayer,
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                    Text = AbilityRules.TranslateResourceString(Engine, text: GameText.YourTurnContinuesText),
                };
                Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: StartGameCallback);
            }
        }

        StrategicMap handSeatToAIStrategicMap = Engine.StrategicMap;
        if (Engine.Hooks.HandSeatToAI(handSeatToAIStrategicMap.Players.GetPlayers(handSeatToAIStrategicMap.CurrentPlayer).PlayerType))
        {
            _ = handSeatToAIStrategicMap.AIExecutor.ActivatePlayer(handSeatToAIStrategicMap.CurrentPlayer);
        }

        Engine.OutputDebugString($"Random Seed: {Engine.StrategicMap.DefendersSeed.ToString(CultureInfo.InvariantCulture)}");
    }

    // PlayerC.PAS:683
    public void ReplayLogbook()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        EventLogbook book = strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).EventLogbook;
        int index = book.FindFirstLog(EndTurnEventLog.ClassId, player: strategicMap.CurrentPlayer, day: strategicMap.Day - 1);
        for (int i = index + 1, last = book.Count - 1; i <= last; i++)
        {
            _ = book[i].Execute(false, trigger: ExecuteTrigger.NewTurn, done: null);
        }
    }

    // PlayerC.PAS:701
    public void ShowNewTurnCallback(EventLog log)
    {
        SetSeatedPlayer(Engine.StrategicMap.CurrentPlayer);
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.ResetTurnTimer();
        strategicMap.EnableTurnTimer();
        if (strategicMap.CurrentPlayer is not null)
        {
            ReplayLogbook();
        }
    }

    // PlayerC.PAS:709
    public void StartGameCallback(EventLog log)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.SeatedPlayer is null)
        {
            SetSeatedPlayer(strategicMap.CurrentPlayer);
        }

        Engine.StrategicMap.EnableTurnTimer();
    }

    // PlayerC.PAS:758
    public void DefaultStartMap()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.Players.Update();
        strategicMap.RequestCombatType = strategicMap.ConnectionType == PlayerConnectionType.Email || (strategicMap.ConnectionType == PlayerConnectionType.Local && strategicMap.Players.LocalHumanPlayers.Count > 1);
        strategicMap.ShowIndependentMoves = !strategicMap.RequestCombatType;
    }

    private static readonly string s_itsYourTurnText = "It's your turn!";
    private static readonly string s_areMovingFormat = "%s are moving";
}

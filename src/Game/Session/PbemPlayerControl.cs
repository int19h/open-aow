// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;

using Aow.Formats;
using Aow.Game.Events;

using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;

using Aow.Game.World.Map;

using Aow.Rtl;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Session;

// local player
public sealed class PbemPlayerControl(CustomNode? owner) : TurnPlayerControl(owner)
{
    public new const int ClassId = 131_667;
    private PlayerId? _localPlayer = PlayerId.Independent;

    // PlayerC.PAS:984
    public override void NewTurn(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Players.GetPlayers(player).PbemSettings.Status.Contains(PbemPlayerStatuses.NewTurn) || strategicMap.Players.GetPlayers(player).PlayerType != PlayerType.Human || strategicMap.Players.GetPlayers(player).Status == PlayerStatus.Terminated)
        {
            base.NewTurn(player);
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            Player? players = engineStrategicMap.Players.GetPlayers(player);
            engineStrategicMap.Players.GetPlayers(player).PbemSettings.Status = (players.PbemSettings.Status & ~(PbemPlayerStatuses.NewTurn | PbemPlayerStatuses.TurnDone)) | PbemPlayerStatuses.Playing;
        }
        else
        {
            StrategicMap setCurrentPlayerStrategicMap = Engine.StrategicMap;
            if (setCurrentPlayerStrategicMap.Players.HumanPlayers.Count > 1 || player != _localPlayer)
            {
                setCurrentPlayerStrategicMap.CurrentPlayer = player;
                Player? players = setCurrentPlayerStrategicMap.Players.GetPlayers(player);
                setCurrentPlayerStrategicMap.Players.GetPlayers(player).PbemSettings.Status = players.PbemSettings.Status | PbemPlayerStatuses.NewTurn;
                SendEmailGameEventLog log = new(null, holder: CreationHolder()) { Mode = 2, SendPlayer = player };
                setCurrentPlayerStrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: SendEmailGameCallback);
            }
            else
            {
                base.NewTurn(player);
                StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
                Player? players = getPlayersStrategicMap.Players.GetPlayers(player);
                getPlayersStrategicMap.Players.GetPlayers(player).PbemSettings.Status = (players.PbemSettings.Status & ~(PbemPlayerStatuses.NewTurn | PbemPlayerStatuses.TurnDone)) | PbemPlayerStatuses.Playing;
            }
        }
    }

    // PlayerC.PAS:1194
    public override void StartNewMap()
    {
        DefaultStartMap();
        NewDay();
        int i = 0;
        StrategicMap strategicMap = Engine.StrategicMap;
        int last = strategicMap.Players.Count - 1;
        for (; i <= last; i += 1)
        {
            if (i == 0 || strategicMap.Players.GetPlayers(i).PlayerType != PlayerType.Independent)
            {
                strategicMap.Players.GetPlayers(i).Status = PlayerStatus.Playing;
            }
        }

        i = 0;
        while (true)
        {
            bool condition = i < strategicMap.TurnOrder.Count;
            if (condition)
            {
                condition = strategicMap.Players.GetPlayers(strategicMap.TurnOrder[i]).PlayerType != PlayerType.Human;
            }

            if (!condition)
            {
                break;
            }

            i += 1;
        }

        // With no human in the turn order the scan stops at the count, and the read past the end gives the stored default, as TByteList.Get does.
        PlayerId player = strategicMap.TurnOrder.ItemOrDefault(i, defaultValue: strategicMap.TurnOrderDefault);
        Player? players = strategicMap.Players.GetPlayers(player);
        bool test = Engine.EmailGames.FindEmailGame(players.PbemSettings.EmailGame) is not null;
        if (test)
        {
            test = CompareText(b: Engine.Registry.GetLocalEmailAddress(), a: Engine.StrategicMap.Players.GetPlayers(player).PbemSettings.EmailGame.EmailAddress) == 0;
        }

        if (test)
        {
            _localPlayer = player;
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            Player? fPlayersPlayers = engineStrategicMap.Players.GetPlayers(player);
            engineStrategicMap.Players.GetPlayers(player).PbemSettings.Status = fPlayersPlayers.PbemSettings.Status | PbemPlayerStatuses.NewTurn;
        }
        else
        {
            Engine.StrategicMap.SetSeatedPlayer(null);
        }

        // A turn order that holds only the independent slot reads the stored default here, as TByteList.Get does.
        StrategicMap turnOrderStrategicMap = Engine.StrategicMap;
        NewTurn(turnOrderStrategicMap.TurnOrder.ItemOrDefault(1, defaultValue: turnOrderStrategicMap.TurnOrderDefault));
    }

    // PlayerC.PAS:1187
    public override void StartLoadedMap()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!IsEmpty(strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).Settings))
        {
            ValidatePassword(strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).Settings);
        }
        else
        {
            ValidateLoadedMap();
        }
    }

    // PlayerC.PAS:1184
    public override void PasswordValidated() => ValidateLoadedMap();

    // PlayerC.PAS:1230
    public override void ExitGame(ExitGameMode mode, ExitGameCallBack? done)
    {
        // The e-mail save window stays. A close replaces the waiting exit. A second Exit or Load
        // is refused. The original ignored the continuation.
        if (ReplaceOrRefuseWaitingExit(mode, done: done))
        {
            return;
        }

        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).PbemSettings.Status.Contains(PbemPlayerStatuses.Playing))
        {
            if (DocumentKind.Map.HasExtension(ExtractFileExt(strategicMap.FileName)))
            {
                StoreExitContinuation(mode, done: done);
                SaveGameEventLog log = new(null, holder: CreationHolder());
                StrategicMap engineStrategicMap = Engine.StrategicMap;
                log.Title = AbilityRules.TranslateResourceString(Engine, text: s_saveEmailGameText);
                if (!IsEmpty(engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer).PbemSettings.EmailGame.Name))
                {
                    log.DefaultName = $"{engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer).PbemSettings.EmailGame.Name}.asg";
                }

                log.Directory = $"{Engine.StartupDirectory}EmailIn\\";
                engineStrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ExitGameSaveAsCallback);
            }
            else
            {
                // A game file outside EmailIn and EmailOut takes the name the host writes (own-formats.md 4.2).
                // A stored name the host refuses shows the save warning and does not exit.
                StrategicMap writeNameStrategicMap = Engine.StrategicMap;
                string stored = writeNameStrategicMap.FileName;
                try
                {
                    string written = FileBoundary.WriteName(stored);
                    Engine.SaveHsm(written, progress: null, profile: GameProfile.WorldMap);
                    writeNameStrategicMap.FileName = written;
                    Engine.StrategicMap.ExecuteExitGame();
                    done?.Invoke(mode, hasExited: true);
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(stored)]);
                    Engine.StrategicMap.ShowWarning(format);
                    done?.Invoke(mode, hasExited: false);
                }
            }
        }
        else
        {
            Engine.StrategicMap.ExecuteExitGame();
            done?.Invoke(mode, hasExited: true);
        }
    }

    // PlayerC.PAS:1053
    public override void EndTurn(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Players.GetPlayers(player).PlayerType == PlayerType.Human && strategicMap.Players.GetPlayers(player).Status == PlayerStatus.Playing)
        {
            if (DocumentKind.Map.HasExtension(ExtractFileExt(strategicMap.FileName)))
            {
                SaveGameEventLog saveLog = new(null, holder: CreationHolder());
                StrategicMap engineStrategicMap = Engine.StrategicMap;
                saveLog.Title = AbilityRules.TranslateResourceString(Engine, text: s_saveEmailGameText);
                if (!IsEmpty(engineStrategicMap.Players.GetPlayers(player).PbemSettings.EmailGame.Name))
                {
                    saveLog.DefaultName = $"{engineStrategicMap.Players.GetPlayers(player).PbemSettings.EmailGame.Name}.asg";
                }

                saveLog.Directory = $"{Engine.StartupDirectory}EmailIn\\";
                engineStrategicMap.TriggerTypedExecuteEventLog(saveLog, isImmediate: false, done: EndTurnGameSavedCallback);
            }
            else
            {
                StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
                Player? players = getPlayersStrategicMap.Players.GetPlayers(player);
                PbemPlayerStatuses previousStatus = players.PbemSettings.Status;
                players.PbemSettings.Status = (previousStatus | PbemPlayerStatuses.TurnDone) & ~PbemPlayerStatuses.Playing;
                string written = getPlayersStrategicMap.FileName;
                bool saved;
                try
                {
                    // A game file outside EmailIn and EmailOut takes the name the host writes (own-formats.md 4.2).
                    written = FileBoundary.WriteName(written);
                    Engine.SaveHsm(written, progress: null, profile: GameProfile.WorldMap);
                    getPlayersStrategicMap.FileName = written;
                    saved = true;
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    players.PbemSettings.Status = previousStatus;
                    saved = false;
                }

                if (saved)
                {
                    base.EndTurn(Engine.StrategicMap.CurrentPlayer);
                }
                else
                {
                    string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(written)]);
                    getPlayersStrategicMap.ShowWarning(format);
                }
            }
        }
        else
        {
            // The argument names the player to end (deviations.md section 102).
            base.EndTurn(player);
        }
    }

    // PlayerC.PAS:887
    public void TerminateEmailGame() => Engine.StrategicMap.ExitGame(ExitGameMode.Exit, done: null);

    // PlayerC.PAS:890
    public void TerminateEmailGameCallback(EventLog log) => TerminateEmailGame();

    // PlayerC.PAS:893
    public void SendEmailGameAutomatedCallback(SmtpEventLog log)
    {
        _ = RtlHost.Files.DeleteFile(log.FileName);
        if (!log.Success)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            SendEmailGameEventLog sendLog = new(null, holder: CreationHolder()) { Mode = 1, SendPlayer = strategicMap.CurrentPlayer };
            strategicMap.TriggerExecuteEventLog(sendLog, isImmediate: false, done: SendEmailGameCallback);
        }
        else
        {
            TerminateEmailGame();
        }
    }

    // PlayerC.PAS:909
    public void SendEmailGameManualCallback(SaveGameEventLog log)
    {
        bool failed;
        if (!IsEmpty(log.FileName))
        {
            try
            {
                Engine.SaveHsm(log.FileName, progress: null, profile: GameProfile.WorldMap);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.GameSavedFormat), arguments: [RtlHost.Files.HostPath(log.FileName)]);
                Engine.StrategicMap.ShowMessage(format);
                failed = false;
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                failed = true;
            }
        }
        else
        {
            failed = true;
        }

        MessageEventLog messageLog;
        if (failed)
        {
            messageLog = new MessageEventLog(null, holder: CreationHolder());
            string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat) + ".", arguments: [RtlHost.Files.HostPath(log.FileName)]);
            messageLog.Message.Text = format;
            Engine.StrategicMap.TriggerExecuteEventLog(messageLog, isImmediate: false, done: TerminateEmailGameCallback);
        }
        else
        {
            messageLog = new MessageEventLog(null, holder: CreationHolder());
            string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_gameSuccessfullySavedText) + ".", arguments: [RtlHost.Files.HostPath(log.FileName)]);
            messageLog.Message.Text = format;
            Engine.StrategicMap.TriggerExecuteEventLog(messageLog, isImmediate: false, done: TerminateEmailGameCallback);
        }
    }

    // PlayerC.PAS:938
    public void SendEmailGameCallback(EventLog log)
    {
        switch (((SendEmailGameEventLog)log).Mode)
        {
            case 2:
                TerminateEmailGame();
                break;
            case 1:
                StrategicMap strategicMap = Engine.StrategicMap;
                SaveGameEventLog saveLog = new(null, holder: CreationHolder())
                {
                    Title = AbilityRules.TranslateResourceString(Engine, text: s_saveEmailGameText),
                    DefaultName = strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).PbemSettings.EmailGame.Name,
                    // The outgoing turn files sit beside the incoming ones, as EmailIn is placed above.
                    Directory = $"{Engine.StartupDirectory}EmailOut\\"
                };
                strategicMap.TriggerTypedExecuteEventLog(saveLog, isImmediate: false, done: SendEmailGameManualCallback);
                break;
            case 0:
                // The original saves the turn file to the temporary directory and sends it by SMTP.
                // The port has no mail service (design.md open question 7), so the temporary copy
                // has nothing to go to. The player is told, and the game goes on as after a failed
                // send (SendEmailGameAutomatedCallback): the send dialog asks again for a manual save.
                // The original shows the SMTP dialog first. The port skips it, and no game path
                // raises SmtpEventLog until open question 7 is decided. Only tests reach that dialog.
                LegacyApplication.ShowMessage(SmtpSender.NotAvailableText);
                StrategicMap sendStrategicMap = Engine.StrategicMap;
                SendEmailGameEventLog sendLog = new(null, holder: CreationHolder())
                {
                    Mode = 1,
                    SendPlayer = sendStrategicMap.CurrentPlayer
                };
                sendStrategicMap.TriggerExecuteEventLog(sendLog, isImmediate: false, done: SendEmailGameCallback);
                break;
            default:
                break;
        }
    }

    // PlayerC.PAS:1018
    public void TriggerGameRestartedEvents(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        using HeldLock synchronized = strategicMap.Synchronize();
        RestartGameEventLog log = new(null, holder: CreationHolder()) { Player = player };
        string name = strategicMap.Players.GetPlayers(player).GetName();
        string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_gameRestartEventLogFormat), arguments: [name]);
        log.Message.Text = format;
        EventLog.DistributeEventLog(log, execute: false);
    }

    // PlayerC.PAS:1031
    public void EndTurnGameSavedCallback(SaveGameEventLog log)
    {
        bool failed;
        if (!IsEmpty(log.FileName))
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            Player? players = strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer);
            PbemPlayerStatuses previousStatus = players.PbemSettings.Status;
            players.PbemSettings.Status = (previousStatus | PbemPlayerStatuses.TurnDone) & ~PbemPlayerStatuses.Playing;
            try
            {
                Engine.SaveHsm(log.FileName, progress: null, profile: GameProfile.WorldMap);
                failed = false;
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                players.PbemSettings.Status = previousStatus;
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(log.FileName)]);
                strategicMap.ShowWarning(format);
                failed = true;
            }

            if (!failed)
            {
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.GameSavedFormat), arguments: [RtlHost.Files.HostPath(log.FileName)]);
                strategicMap.ShowMessage(format);
                using HeldLock synchronized = strategicMap.Synchronize();
                base.EndTurn(strategicMap.CurrentPlayer);
            }
        }
        else
        {
            failed = true;
        }

        if (failed)
        {
            StrategicMap triggerEndTurnEventStrategicMap = Engine.StrategicMap;
            triggerEndTurnEventStrategicMap.TriggerEndTurnEvent(triggerEndTurnEventStrategicMap.CurrentPlayer);
        }
    }

    // PlayerC.PAS:1094
    public void StartLoadedEmailGame()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer).PbemSettings.EmailGame.LastDay = strategicMap.Day;
        Player? players = strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer);
        _ = Engine.EmailGames.UpdateGame(players.PbemSettings.EmailGame);
        StrategicMap engineStrategicMap = Engine.StrategicMap;
        Player? fPlayersPlayers = engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer);
        engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer).PbemSettings.Status = fPlayersPlayers.PbemSettings.Status | PbemPlayerStatuses.Playing;
        if (engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer).PbemSettings.Status.Contains(PbemPlayerStatuses.NewTurn))
        {
            using HeldLock synchronized = engineStrategicMap.Synchronize();
            DefaultStartMap();
            engineStrategicMap.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(engineStrategicMap.CurrentPlayer));
            NewTurn(Engine.StrategicMap.CurrentPlayer);
        }
        else
        {
            ContinueLoadedMap();
        }
    }

    // PlayerC.PAS:1111
    public void ContinueRestartedGameCallback(MessageEventLog log)
    {
        if (log.PressedButton == PressedEventLogButton.Yes)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            using (strategicMap.Synchronize())
            {
                TriggerGameRestartedEvents(strategicMap.CurrentPlayer);
            }

            StartLoadedEmailGame();
        }
        else
        {
            Engine.StrategicMap.ExecuteExitGame();
        }
    }

    // PlayerC.PAS:1123
    public void ContinueTurnDoneGameCallback(MessageEventLog log)
    {
        if (log.PressedButton == PressedEventLogButton.Yes)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            using HeldLock synchronized = strategicMap.Synchronize();
            DefaultStartMap();
            strategicMap.TokenManager.TokenExecutor.ActivateTokenControl(PlayerIdExtensions.ToOriginal(strategicMap.CurrentPlayer));
            EndTurn(Engine.StrategicMap.CurrentPlayer);
        }
        else
        {
            Engine.StrategicMap.ExecuteExitGame();
        }
    }

    // PlayerC.PAS:1136
    public void ValidateLoadedMap()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        _localPlayer = strategicMap.CurrentPlayer;
        Player? players = strategicMap.Players.GetPlayers(strategicMap.CurrentPlayer);
        if (Engine.EmailGames.FindEmailGame(players.PbemSettings.EmailGame) is null)
        {
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            Player? fPlayersPlayers = engineStrategicMap.Players.GetPlayers(engineStrategicMap.CurrentPlayer);
            bool restarted = Engine.EmailGames.EmailGameRestarted(fPlayersPlayers.PbemSettings.EmailGame);
            StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
            Player? playerForAddress = getPlayersStrategicMap.Players.GetPlayers(getPlayersStrategicMap.CurrentPlayer);
            Player? playerForName = getPlayersStrategicMap.Players.GetPlayers(getPlayersStrategicMap.CurrentPlayer);
            EmailGame emailGame = Engine.EmailGames.CreateEmailGame(playerForName.PbemSettings.EmailGame.Name, playerForAddress.PbemSettings.EmailGame.EmailAddress);
            StrategicMap setGameStrategicMap = Engine.StrategicMap;
            setGameStrategicMap.Players.GetPlayers(setGameStrategicMap.CurrentPlayer).PbemSettings.SetGame(emailGame);
            if (restarted)
            {
                TriggerGameRestartedEvents(Engine.StrategicMap.CurrentPlayer);
            }

            StartLoadedEmailGame();
        }
        else
        {
            StrategicMap playersStrategicMap = Engine.StrategicMap;
            Player? fPlayersPlayers = playersStrategicMap.Players.GetPlayers(playersStrategicMap.CurrentPlayer);
            MessageEventLog log;
            if (Engine.EmailGames.EmailGameRestarted(fPlayersPlayers.PbemSettings.EmailGame))
            {
                SetSeatedPlayer(null);
                log = new MessageEventLog(null, holder: CreationHolder())
                {
                    Buttons = MessageEventLogButtons.YesNo,
                    Title = AbilityRules.TranslateResourceString(Engine, text: GameText.WarningText),
                };
                string pbemRestartCheat = AbilityRules.TranslateResourceString(Engine, text: s_pbemRestartCheatText);
                log.Message.Text = pbemRestartCheat;
                _ = log.Message.Add("");
                string translatedText = AbilityRules.TranslateResourceString(Engine, text: s_doYouWantToContinueText);
                _ = log.Message.Add(translatedText);
                Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ContinueRestartedGameCallback);
            }
            else
            {
                SetSeatedPlayer(null);
                StrategicMap currentPlayerStrategicMap = Engine.StrategicMap;
                if ((currentPlayerStrategicMap.Players.GetPlayers(currentPlayerStrategicMap.CurrentPlayer).PbemSettings.Status & (PbemPlayerStatuses.NewTurn | PbemPlayerStatuses.TurnDone)) == PbemPlayerStatuses.TurnDone)
                {
                    log = new MessageEventLog(null, holder: CreationHolder())
                    {
                        Title = AbilityRules.TranslateResourceString(Engine, text: GameText.WarningText),
                        Buttons = MessageEventLogButtons.YesNo,
                    };
                    string pbemGameEnded = AbilityRules.TranslateResourceString(Engine, text: s_pbemGameEndedText);
                    log.Message.Text = pbemGameEnded;
                    _ = log.Message.Add("");
                    string translatedText = AbilityRules.TranslateResourceString(Engine, text: s_doYouWantToContinueText);
                    _ = log.Message.Add(translatedText);
                    Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ContinueTurnDoneGameCallback);
                }
                else
                {
                    StartLoadedEmailGame();
                }
            }
        }
    }

    // PlayerC.PAS:1219
    public void ExitGameSaveAsCallback(SaveGameEventLog log)
    {
        if (!IsEmpty(log.FileName))
        {
            try
            {
                Engine.SaveHsm(log.FileName, progress: null, profile: GameProfile.WorldMap);
                Engine.StrategicMap.ExecuteExitGame();
                InvokeExitCallback(true);
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(log.FileName)]);
                Engine.StrategicMap.ShowWarning(format);
                InvokeExitCallback(false);
            }
        }
        else
        {
            InvokeExitCallback(false);
        }
    }

    private static readonly string s_doYouWantToContinueText = "Do you want to continue?";
    private static readonly string s_gameRestartEventLogFormat = "Game is restarted for unknown reason, contact %s for more information";
    private static readonly string s_gameSuccessfullySavedText = "Game successfully saved";
    private static readonly string s_pbemGameEndedText = "This game's turn has been ended. Restarting is only allowed for resend purposes.";
    private static readonly string s_pbemRestartCheatText = "This game isn't the original game. Restarting it qualifies you as a cheater!";
    private static readonly string s_saveEmailGameText = "Save email game...";
}

// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Commands;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Session;

// waiting exit, password, disconnected-player list, sync warning shown
public class PlayerControl(CustomNode? owner) : EngineObject(owner)
{
    private const int DayLimitWarningDays = 10;
    private const int GoldShortageMoraleLoss = 5;
    private const int MinimumPlayerMorale = -50;
    private const int DisconnectedPlayerFrameLimit = 150;

    private string _password = "";
    private readonly List<DisconnectedPlayer> _disconnectedPlayers = [];

    private readonly record struct DisconnectedPlayer(int PlayerIndex, int FramesLeft);

    // The question and the write share this decision. Reading the map extension again after the
    // question had named the file opened a second dialog and left the game open (issue 714).
    private readonly record struct ExitSaveChoice(bool AsksForAName, string StoredName, bool IsCampaign)
    {
        public static ExitSaveChoice Decide(GameEngine engine)
        {
            if (engine.Campaign is { } campaign)
            {
                string name = campaign.FileName;
                bool direct = IsDirectCampaignSave(name) && !IsExternal(name);
                return new(AsksForAName: !direct, StoredName: name, IsCampaign: true);
            }

            string mapName = engine.StrategicMap.FileName;
            bool mapDirect = !IsEmpty(mapName)
                && !DocumentKind.Map.HasExtension(ExtractFileExt(mapName))
                && !IsExternal(mapName);
            return new(AsksForAName: !mapDirect, StoredName: mapName, IsCampaign: false);
        }

        private static bool IsDirectCampaignSave(string name)
            => !IsEmpty(name) && DocumentKind.CampaignSave.HasExtension(ExtractFileExt(name));

        private static bool IsExternal(string name)
        {
            try
            {
                return RtlHost.Files.IsExternalPath(name);
            }
            catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
            {
                return false;
            }
        }
    }

    // One value, so an exit with no callback still waits. Taking it out clears the mode, the
    // callback and the save choice together.
    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct WaitingExit(ExitGameMode Mode, ExitGameCallBack? Callback, ExitSaveChoice? SaveChoice)
    {
        public bool Equals(WaitingExit other)
            => throw new NotSupportedException("WaitingExit does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("WaitingExit does not support identity hashing on the game thread (issue 417).");
    }

    private WaitingExit? _waitingExit;

    private bool _outOfSyncShown;

    // PlayerC.PAS:7
    public override void Dispose()
    {
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null && strategicMap.TokenManagerOrNull is not null)
        {
            TokenExecutor tokenExecutor = strategicMap.TokenManager.TokenExecutor;
            tokenExecutor.SetGetSyncValueHandler(null);
            tokenExecutor.SetSyncErrorHandler(null);
        }
        base.Dispose();
    }

    // PlayerC.PAS:70
    public virtual void NewFrame()
    {
        ValidateTurnTiming();
        ValidateDisconnectedPlayers();
    }

    // PlayerC.PAS:76
    public virtual void NewDay()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.Day += 1;
        // A step that fails gives both counts back, so the income, the logbook and the relations go on
        // (deviations.md section 271).
        using (strategicMap.Players.BeginUpdate())
        using (strategicMap.LockRelationsChangedUntilRefresh())
        {
            StartDay();
        }

        if (!GateSwitches.EmulateOriginalBugs)
        {
            strategicMap.UnitControlOrNull?.RefreshStrengthCaches();
            for (int index = strategicMap.Players.Count - 1; index >= 0; index--)
            {
                strategicMap.Players.FindPlayer(index)?.RefreshCropIncome();
            }
        }
    }

    // The steps of NewDay between the two counts.
    private void StartDay()
    {
        for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            TextEventLog log = new NewDayEventLog(null, holder: CreationHolder())
            {
                Text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_newDayFormat), arguments: [Engine.StrategicMap.Day]),
            };
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.DayLimit != 0 && engineStrategicMap.DayLimit - engineStrategicMap.Day <= DayLimitWarningDays)
            {
                string formatDaysLeftString = DurationText.FormatDaysLeftString(Engine, days: engineStrategicMap.DayLimit - engineStrategicMap.Day);
                log.Text = $"{log.Text} ({formatDaysLeftString})";
            }

            log.Player = PlayerId.FromOriginal((sbyte)playerNumber);
            EventLogbook logbook = Engine.StrategicMap.Players[playerNumber].EventLogbook;
            logbook.AddEvent(log);
        }

        StrategicMap generateNewTurnOrderStrategicMap = Engine.StrategicMap;
        if (generateNewTurnOrderStrategicMap.TurnOrderMode == StrategicMapTurnOrderMode.Changing)
        {
            generateNewTurnOrderStrategicMap.GenerateNewTurnOrder();
        }

        StrategicMap resetPlayerRelationsStrategicMap = Engine.StrategicMap;
        if (resetPlayerRelationsStrategicMap.Day == 1)
        {
            resetPlayerRelationsStrategicMap.Races.ResetPlayerRelations();
            if (resetPlayerRelationsStrategicMap.ConnectionType == PlayerConnectionType.Local)
            {
                Engine.Random.Randomize();
                Engine.StrategicMap.InitialRandomSeed = Engine.Random.Seed;
            }

            StrategicMap defendersSeedStrategicMap = Engine.StrategicMap;
            defendersSeedStrategicMap.DefendersSeed = defendersSeedStrategicMap.InitialRandomSeed;
        }

        try
        {
            ITurnCycle.WalkStartDayBelow(Engine.StrategicMap);
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }

        try
        {
            Engine.StrategicMap.OnDayStarted(this);
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }

        StrategicMap dayLimitStrategicMap = Engine.StrategicMap;
        if (dayLimitStrategicMap.DayLimit == dayLimitStrategicMap.Day)
        {
            MessageEventLog messageLog = new(null, holder: CreationHolder())
            {
                Title = AbilityRules.TranslateResourceString(Engine, text: GameText.InfoText),
                Buttons = MessageEventLogButtons.Ok,
                Layout = MessageEventLogLayout.Normal,
            };
            string turnLimitReached = AbilityRules.TranslateResourceString(Engine, text: s_turnLimitReachedText);
            messageLog.Message.Text = turnLimitReached;
            Engine.StrategicMap.TriggerExecuteEventLog(messageLog, isImmediate: false, done: null);
            StrategicMap gameOverStrategicMap = Engine.StrategicMap;
            gameOverStrategicMap.GameOver(gameOverStrategicMap.SeatedPlayer, status: GameOverStatus.Lost);
            for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
            {
                Engine.StrategicMap.GameOver(PlayerId.FromOriginal((sbyte)playerNumber), status: GameOverStatus.Lost);
            }
        }
    }

    // A failed step of a computer player's turn start is logged and is not run again. The later steps
    // still run. A human player's start stops at the failure. The emulation switch keeps that stop
    // (deviations.md section 321).
    protected void Step(PlayerId? player, string name, Action step, string location)
    {
        if (GateSwitches.EmulateOriginalBugs || Engine.StrategicMap.Players[player].PlayerType == PlayerType.Human)
        {
            step();
            return;
        }

        try
        {
            step();
        }
        catch (Exception error) when (error is not (OutOfMemoryException or AccessViolationException))
        {
            HostLog.FallbackWithText(RtlHost.Logger, error: error, text: name, location: location);
        }
    }

    // PlayerC.PAS:177
    public virtual void NewTurn(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day != 1)
        {
            // The gold credit reads Income. Port mode refreshes the crop cache first.
            if (!GateSwitches.EmulateOriginalBugs)
            {
                Step(player, name: "crop income", step: () => strategicMap.Players[player].RefreshCropIncome(), location: nameof(NewTurn));
            }

            Step(player, name: "gold and morale", step: () => CreditGoldAndMorale(player), location: nameof(NewTurn));
        }

        StrategicMap lockUpdateVisibilityStrategicMap = Engine.StrategicMap;
        Step(
            player,
            name: "day",
            step: () =>
            {
                Player? turnPlayerForDay = lockUpdateVisibilityStrategicMap.Players[player];
                turnPlayerForDay.Day += 1;
            },
            location: nameof(NewTurn));
        using (lockUpdateVisibilityStrategicMap.LockUpdateVisibility())
        {
            Step(player, name: "turn-start walk", step: () => ITurnCycle.WalkStartTurnBelow(lockUpdateVisibilityStrategicMap, player: player), location: nameof(NewTurn));
            Step(player, name: "selected army", step: () => lockUpdateVisibilityStrategicMap.UpdateSelectedArmyAfterTurnStart(player), location: nameof(NewTurn));
            Step(player, name: "turn started", step: () => Engine.StrategicMap.OnTurnStarted((sbyte)PlayerIdExtensions.ToOriginal(player)), location: nameof(NewTurn));
            Step(player, name: "complete turn start", step: () => ITurnCycle.WalkCompleteTurnStartBelow(Engine.StrategicMap, player: player), location: nameof(NewTurn));
        }
        // SetMana tests for the victory, and the income of the turn does not pass through it. A victory takes the
        // armies and the structures from the losers, so this test waits for the end of the walks of the turn start.
        // Mana that comes back from a diplomatic offer does pass through SetMana, inside the walk, as in the
        // original (deviations.md section 144).
        if (!GateSwitches.EmulateOriginalBugs)
        {
            Step(player, name: "mana victory", step: () => Engine.StrategicMap.Players[player].MagicControl.CheckManaVictory(), location: nameof(NewTurn));
        }

        StrategicMap debugSaveMap = Engine.StrategicMap;
        if (debugSaveMap.DebugSave)
        {
            try
            {
                if (debugSaveMap.PlayMode == PlayMode.Simultaneous)
                {
                    if (player == PlayerId.Independent)
                    {
                        Engine.SaveHsm($"{Engine.StartupDirectory}DEBUG\\{debugSaveMap.MapName}{debugSaveMap.Day.ToString(CultureInfo.InvariantCulture)}_p{debugSaveMap.SeatedPlayer.ToOriginal().ToString(CultureInfo.InvariantCulture)}{FileBoundary.WriteExtension(DocumentKind.Save)}", progress: null, profile: GameProfile.WorldMap);
                    }
                }
                else
                {
                    StrategicMap toStringStrategicMap = Engine.StrategicMap;
                    Engine.SaveHsm($"{Engine.StartupDirectory}DEBUG\\{toStringStrategicMap.MapName}{toStringStrategicMap.Day.ToString(CultureInfo.InvariantCulture)}-{player.ToOriginal().ToString(CultureInfo.InvariantCulture)}_p{toStringStrategicMap.SeatedPlayer.ToOriginal().ToString(CultureInfo.InvariantCulture)}{FileBoundary.WriteExtension(DocumentKind.Save)}", progress: null, profile: GameProfile.WorldMap);
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
        }
    }

    private void CreditGoldAndMorale(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        Player? turnPlayer = strategicMap.Players[player];
        Player? turnPlayerForIncome = strategicMap.Players[player];
        int upkeep = strategicMap.Players[player].Upkeep;
        strategicMap.Players[player].SetGems(turnPlayer.Gems + turnPlayerForIncome.Income - upkeep);
        StrategicMap engineStrategicMap = Engine.StrategicMap;
        if (engineStrategicMap.Players[player].Gems < 0)
        {
            engineStrategicMap.Players[player].SetGems(0);
            StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
            Player? turnPlayerForMorale = getPlayersStrategicMap.Players[player];
            turnPlayerForMorale.MoraleValue = (turnPlayerForMorale.MoraleValue - GoldShortageMoraleLoss).TruncateToSByte();
            if (getPlayersStrategicMap.Players[player].MoraleValue < MinimumPlayerMorale)
            {
                getPlayersStrategicMap.Players[player].MoraleValue = MinimumPlayerMorale;
            }
        }
        else
        {
            Engine.StrategicMap.Players[player].MoraleValue = 0;
        }

        Engine.StrategicMap.Players[player].SetEndTurn(false);
    }

    // PlayerC.PAS:133
    public virtual void AutoSave()
    {
        string fileName = "";
        if (Engine.StrategicMap.GameType == GameType.Campaign)
        {
            try
            {
                // The autosave takes the extension the host writes (own-formats.md 4.2).
                fileName = $"autosave{FileBoundary.WriteExtension(DocumentKind.CampaignSave)}";
                Engine.SaveCampaign($"{Engine.StartupDirectory}Save\\{fileName}");
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [fileName]);
                Engine.StrategicMap.ShowWarning(format);
            }
        }
        else
        {
            try
            {
                fileName = $"autosave{FileBoundary.WriteExtension(DocumentKind.Save)}";
                Engine.SaveHsm($"{Engine.StartupDirectory}Save\\{fileName}", progress: null, profile: GameProfile.WorldMap);
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [fileName]);
                Engine.StrategicMap.ShowWarning(format);
            }
        }
    }

    // PlayerC.PAS:515
    public virtual void ValidateTurnTiming()
    {
    }

    // PlayerC.PAS:19
    public virtual void Setup()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.ConnectionType == PlayerConnectionType.Network && !strategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            if (strategicMap.PlayerCommunicator.PlayerCommunicationControlOrNull is null)
            {
                throw new InvalidOperationException("Please setup DirectPlayPCC");
            }

            TokenExecutor tokenExecutor = strategicMap.TokenManager.TokenExecutor;
            tokenExecutor.SetGetSyncValueHandler(() => SyncValue);
            tokenExecutor.SetSyncErrorHandler(OutOfSync);
        }
        else
        {
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if ((engineStrategicMap.Status.Contains(HexSpriteMapStatuses.Editting) || engineStrategicMap.ConnectionType is PlayerConnectionType.Local or PlayerConnectionType.Email) && engineStrategicMap.PlayerCommunicator.PlayerCommunicationControlOrNull is null)
            {
                LocalPlayerCommunicationControl playerCommunicationControl = new(this);
                playerCommunicationControl.Setup(engineStrategicMap.Players.Count);
                StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
                for (int playerNumber = 0, last = getPlayersStrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                {
                    if (getPlayersStrategicMap.Players[playerNumber].PlayerType == PlayerType.Human)
                    {
                        playerCommunicationControl.SetConnectionMode(PlayerId.FromInt32(playerNumber), mode: ConnectionMode.Local);
                    }
                    else
                    {
                        playerCommunicationControl.SetConnectionMode(PlayerId.FromInt32(playerNumber), mode: ConnectionMode.Global);
                    }
                }

                _ = getPlayersStrategicMap.PlayerCommunicator.ActivatePlayerCommunicationControl(playerCommunicationControl);
                Engine.StrategicMap.Players.Update();
            }
        }
    }

    // PlayerC.PAS:224
    public virtual void StartNewMap()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        for (int playerNumber = 0, last = strategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            if (playerNumber == 0 || strategicMap.Players[playerNumber].PlayerType != PlayerType.Independent)
            {
                strategicMap.Players[playerNumber].Status = PlayerStatus.Playing;
            }
        }
    }

    // PlayerC.PAS:233
    public virtual void StartLoadedMap()
    {
    }

    // PlayerC.PAS:463
    public virtual void PasswordFailed() => Engine.StrategicMap.ExecuteExitGame();

    // PlayerC.PAS:468
    public virtual void PasswordValidated()
    {
    }

    // PlayerC.PAS:236
    public virtual void SetPlayerGameOverStatus(PlayerId? player, GameOverStatus status) => Engine.StrategicMap.Players[player].SetGameOverStatus(status);

    // PlayerC.PAS:241
    public virtual void GameOver(PlayerId? player, GameOverStatus status)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Players[player].GameOverStatus != status && strategicMap.Players[player].Status != PlayerStatus.Terminated)
        {
            using (strategicMap.LockGameOverEvent())
            {
                SetPlayerGameOverStatus(player, status);
                if (status == GameOverStatus.Lost)
                {
                    StrategicMap engineStrategicMap = Engine.StrategicMap;
                    if (!engineStrategicMap.AlliedVictory)
                    {
                        if (engineStrategicMap.Players.ActivePlayers.Count == 1)
                        {
                            GameOver(engineStrategicMap.Players.ActivePlayers[0], status: GameOverStatus.Won);
                        }
                    }
                    else
                    {
                        if (Engine.StrategicMap.Players.AreActivePlayersAllied)
                        {
                            for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                            {
                                if (playerNumber != PlayerIdExtensions.ToOriginal(player) && Engine.StrategicMap.Players[playerNumber].Status == PlayerStatus.Playing && Engine.StrategicMap.Players[playerNumber].GameOverStatus != GameOverStatus.Lost)
                                {
                                    SetPlayerGameOverStatus(PlayerId.FromOriginal((sbyte)playerNumber), status: GameOverStatus.Won);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (status == GameOverStatus.Won)
                    {
                        for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                        {
                            if (playerNumber != PlayerIdExtensions.ToOriginal(player) && Engine.StrategicMap.Players[playerNumber].Status == PlayerStatus.Playing && Engine.StrategicMap.Players[playerNumber].GameOverStatus != GameOverStatus.Lost)
                            {
                                StrategicMap getDiplomaticRelationStrategicMap = Engine.StrategicMap;
                                if (getDiplomaticRelationStrategicMap.Players.GetDiplomaticRelation(player, otherPlayer: PlayerId.FromOriginal((sbyte)playerNumber)) == DiplomaticRelation.Alliance && getDiplomaticRelationStrategicMap.AlliedVictory)
                                {
                                    SetPlayerGameOverStatus(PlayerId.FromOriginal((sbyte)playerNumber), status: GameOverStatus.Won);
                                }
                                else
                                {
                                    SetPlayerGameOverStatus(PlayerId.FromOriginal((sbyte)playerNumber), status: GameOverStatus.Lost);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    // PlayerC.PAS:274
    public virtual void GameOverEventHandled(PlayerId? player) => Engine.StrategicMap.Players[player].Status = PlayerStatus.Terminated;

    // The prompt names the file the save writes. A stored name the host refuses stays
    // unexpanded. The caller assigns the exit state only after this name is known.
    private static string PromptFileName(string stored)
    {
        try
        {
            return ExtractFileName(FileBoundary.WriteName(stored));
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
        {
            try
            {
                return ExtractFileName(stored);
            }
            catch (Exception fallback) when (fallback is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
            {
                return stored;
            }
        }
    }

    // PlayerC.PAS:388
    public virtual void ExitGame(ExitGameMode mode, ExitGameCallBack? done)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Combat is null)
        {
            MessageEventLog log;
            if (strategicMap.ConnectionType == PlayerConnectionType.Network && strategicMap.GameStatus != StrategicMapGameStatus.Terminated && strategicMap.GameType != GameType.Tutorial && strategicMap.Players.HumanPlayers.Count > 1)
            {
                if (strategicMap.PlayMode == PlayMode.Simultaneous || strategicMap.CurrentPlayer == strategicMap.SeatedPlayer)
                {
                    // A close replaces the waiting exit and keeps this question. A second Exit or
                    // Load is refused. The original replaced the callback and asked again.
                    if (ReplaceOrRefuseWaitingExit(mode, done: done))
                    {
                        return;
                    }

                    _waitingExit = new WaitingExit(mode, Callback: done, SaveChoice: null);
                    log = new MessageEventLog(null, holder: CreationHolder())
                    {
                        Title = AbilityRules.TranslateResourceString(Engine, text: s_confirmText),
                        Buttons = MessageEventLogButtons.YesNoCancel,
                        Layout = MessageEventLogLayout.Normal,
                    };
                    string yourAboutToExitAMultiPlayerGame = AbilityRules.TranslateResourceString(Engine, text: s_yourAboutToExitMultiPlayerGameText);
                    _ = log.Message.Add(yourAboutToExitAMultiPlayerGame);
                    string translatedText = AbilityRules.TranslateResourceString(Engine, text: s_doYouWantToContinueExitingText);
                    _ = log.Message.Add(translatedText);
                    Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ExitNetworkGameCallback);
                }
                else
                {
                    log = new MessageEventLog(null, holder: CreationHolder())
                    {
                        Title = AbilityRules.TranslateResourceString(Engine, text: GameText.MessageText),
                        Buttons = MessageEventLogButtons.Ok,
                        Layout = MessageEventLogLayout.Normal,
                    };
                    string pleaseWaitTillItIsYourTurn = AbilityRules.TranslateResourceString(Engine, text: s_pleaseWaitTillItIsYourTurnText);
                    _ = log.Message.Add(pleaseWaitTillItIsYourTurn);
                    Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: null);
                }
            }
            else
            {
                StrategicMap engineStrategicMap = Engine.StrategicMap;
                if (engineStrategicMap.Status.Contains(HexSpriteMapStatuses.Modified) && engineStrategicMap.GameStatus != StrategicMapGameStatus.Terminated && engineStrategicMap.GameType != GameType.Tutorial)
                {
                    if (_waitingExit is null)
                    {
                        if (mode != ExitGameMode.Reload)
                        {
                            GameEngine promptEngine = Engine;
                            ExitSaveChoice choice = ExitSaveChoice.Decide(promptEngine);
                            // Only a campaign save is a direct target. A definition asks for a name
                            // (deviations.md section 103).
                            string? namedFile = choice.AsksForAName ? null : PromptFileName(choice.StoredName);
                            _waitingExit = new WaitingExit(mode, Callback: done, SaveChoice: choice);
                            log = new MessageEventLog(null, holder: CreationHolder())
                            {
                                Title = AbilityRules.TranslateResourceString(Engine, text: s_confirmText),
                                Buttons = MessageEventLogButtons.YesNoCancel,
                                Layout = MessageEventLogLayout.Normal,
                            };
                            if (namedFile is not null)
                            {
                                // The message names the file the save writes (own-formats.md 4.2).
                                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_saveGameFormat), arguments: [namedFile]);
                                _ = log.Message.Add(format);
                            }
                            else
                            {
                                string doYouWantToSaveThisGame = AbilityRules.TranslateResourceString(Engine, text: s_doYouWantToSaveThisGameText);
                                _ = log.Message.Add(doYouWantToSaveThisGame);
                            }

                            Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: SaveGameOnExitCallback);
                        }
                        else
                        {
                            // Reload comes from the load window, which passes a callback.
                            done!(mode, hasExited: true);
                        }
                    }
                    else
                    {
                        // A window close replaces the waiting exit, including one with no callback.
                        // A second Exit or Load is refused. The original called the waiting callback
                        // with false and left it set, so the answer ran that callback again.
                        _ = ReplaceOrRefuseWaitingExit(mode, done: done);
                    }
                }
                else
                {
                    Engine.StrategicMap.ExecuteExitGame();
                }
            }
        }
        else
        {
            done?.Invoke(mode, hasExited: false);
        }
    }

    // PlayerC.PAS:153
    public virtual void EndTurn(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        using HeldLock relationsLock = strategicMap.LockRelationsChangedUntilRefresh();
        if (player == strategicMap.SeatedPlayer)
        {
            Player? endingPlayer = strategicMap.Players[player];
            endingPlayer.SetEndTurn(true);
            if (endingPlayer is not null)
            {
                (int x, int y, int mapLevel) = Engine.StrategicMap.ViewCenter;
                endingPlayer.View = new MapCoordinate(unchecked((sbyte)(byte)x), unchecked((sbyte)(byte)y), unchecked((sbyte)(byte)mapLevel));
            }
        }

        ITurnCycle.WalkEndTurnBelow(Engine.StrategicMap, player: player);
    }

    // Seats the first local human. An empty list seats nobody. Under the switch an empty list
    // seats the independent player (deviations.md section 31).
    internal void SeatFirstLocalHuman()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        PlayerId? localHuman = strategicMap.Players.FirstLocalHuman();
        if (localHuman is not null)
        {
            strategicMap.SetSeatedPlayer(localHuman);
        }
    }

    // PlayerC.PAS:279
    public virtual void SetSeatedPlayer(PlayerId? player)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (player != strategicMap.SeatedPlayer)
        {
            strategicMap.SeatedPlayer = player;
            strategicMap.NotifySeatedPlayerChanged();
            Engine.StrategicMap.ResetSeatedPlayerView();
        }
    }

    // PlayerC.PAS:518
    public virtual void ValidateDisconnectedPlayers()
    {
        for (int i = _disconnectedPlayers.Count - 1; i >= 0; i--)
        {
            int playerNumber = _disconnectedPlayers[i].PlayerIndex;
            StrategicMap strategicMap = Engine.StrategicMap;
            if (strategicMap.Players[playerNumber].GameOverStatus == GameOverStatus.None)
            {
                // The setup of the map activates the first token control, and one is active from then on.
                if (strategicMap.TokenManager.PlayerReady(strategicMap.CurrentPlayer) && strategicMap.TokenManager.TokenExecutor.ActiveTokenControl!.Count == 0)
                {
                    int framesLeft = _disconnectedPlayers[i].FramesLeft;
                    if (framesLeft > 0)
                    {
                        framesLeft -= 1;
                        _disconnectedPlayers[i] = _disconnectedPlayers[i] with { FramesLeft = framesLeft };
                    }

                    if (framesLeft == 0)
                    {
                        PlayerConnectionEventLog log = new(null, holder: CreationHolder());
                        log.Setup(PlayerId.FromOriginal((sbyte)playerNumber), reason: PlayerConnectionEventLog.PlayerConnectionReason.Lost);
                        Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: null);
                        _disconnectedPlayers.RemoveAt(i);
                    }
                }
            }
            else
            {
                _disconnectedPlayers.RemoveAt(i);
            }
        }
    }

    // PlayerC.PAS:556
    public virtual void ConnectionLost()
    {
        PlayerConnectionEventLog log = new(null, holder: CreationHolder());
        log.Setup(null, reason: PlayerConnectionEventLog.PlayerConnectionReason.Lost);
        Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: false, done: null);
    }

    // PlayerC.PAS:289
    public virtual bool LockAI()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        return strategicMap.ConnectionType == PlayerConnectionType.Local && !strategicMap.RequestCombatType && strategicMap.AILockCount != 0;
    }

    // PlayerC.PAS:49
    public int SyncValue => Engine.StrategicMap.DefendersSeed;

    // PlayerC.PAS:54
    public void OutOfSync(object sender)
    {
        // The executor reports a sync error while it runs the events of its active token control.
        if (Engine.StrategicMap.TokenManager.TokenExecutor.ActiveTokenControl!.Active)
        {
            if (!_outOfSyncShown)
            {
                PlayerConnectionEventLog log = new(null, holder: CreationHolder());
                log.Setup(null, reason: PlayerConnectionEventLog.PlayerConnectionReason.OutOfSync);
                StrategicMap strategicMap = Engine.StrategicMap;
                strategicMap.TriggerExecuteEventLog(log, isImmediate: strategicMap.Combat is not null, done: null);
                _outOfSyncShown = true;
            }
            else
            {
                Engine.StrategicMap.TokenManager.TokenExecutor.Lock();
            }
        }
    }

    // A close replaces a waiting exit, including one with no callback. Exit and Load leave that
    // exit in place and answer the new request once with false. The earlier callback runs once,
    // and the waiting exit is clear before that call. True means the caller does not ask again.
    protected bool ReplaceOrRefuseWaitingExit(ExitGameMode mode, ExitGameCallBack? done)
    {
        if (_waitingExit is not WaitingExit waiting)
        {
            return false;
        }

        if (mode != ExitGameMode.Terminate)
        {
            done?.Invoke(mode, hasExited: false);
            return true;
        }

        bool restore = waiting.SaveChoice is not null;
        _waitingExit = null;
        waiting.Callback?.Invoke(waiting.Mode, hasExited: false);
        _waitingExit = new WaitingExit(
            ExitGameMode.Terminate,
            Callback: done,
            SaveChoice: restore ? ExitSaveChoice.Decide(Engine) : null);
        return true;
    }

    protected void StoreExitContinuation(ExitGameMode mode, ExitGameCallBack? done)
        => _waitingExit = new WaitingExit(mode, Callback: done, SaveChoice: null);

    // The waiting exit is taken out before the continuation runs, so a throw leaves nothing waiting.
    protected void InvokeExitCallback(bool hasExited)
    {
        WaitingExit? waiting = _waitingExit;
        _waitingExit = null;
        if (waiting is WaitingExit exit)
        {
            exit.Callback?.Invoke(exit.Mode, hasExited: hasExited);
        }
    }

    // PlayerC.PAS:313
    public void ExitSaveGameCallback(SaveGameEventLog log)
    {
        bool hasExited = false;
        if (!IsEmpty(log.FileName))
        {
            try
            {
                if (Engine.Campaign is not null)
                {
                    Engine.SaveCampaign(log.FileName);
                }
                else
                {
                    Engine.SaveHsm(log.FileName, progress: null, profile: GameProfile.WorldMap);
                }

                Engine.StrategicMap.ExecuteExitGame();
                hasExited = true;
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(log.FileName)]);
                Engine.StrategicMap.ShowWarning(format);
            }
        }

        InvokeExitCallback(hasExited);
    }

    // PlayerC.PAS:326
    public void SaveGameOnExitCallback(MessageEventLog log)
    {
        ExitSaveChoice choice = _waitingExit?.SaveChoice ?? ExitSaveChoice.Decide(Engine);
        if (_waitingExit is WaitingExit waiting)
        {
            _waitingExit = waiting with { SaveChoice = null };
        }
        if (log.PressedButton == PressedEventLogButton.Yes)
        {
            if (choice.AsksForAName)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                SaveGameEventLog saveLog = new(null, holder: CreationHolder());
                string fileName = Path.GetFileName(choice.StoredName.Replace('\\', Path.DirectorySeparatorChar));
                if (IsEmpty(fileName))
                {
                    fileName = Path.GetFileName(strategicMap.FileName.Replace('\\', Path.DirectorySeparatorChar));
                }

                saveLog.DefaultName = !IsEmpty(fileName)
                    ? FileDialogWindow.SaveBaseName(fileName, kind: DocumentKind.ForExtension(ExtractFileExt(fileName)), isFromFile: true)
                    : strategicMap.MapName;
                saveLog.Directory = $"{Engine.StartupDirectory}Save\\";
                strategicMap.TriggerTypedExecuteEventLog(saveLog, isImmediate: false, done: ExitSaveGameCallback);
            }
            else
            {
                GameEngine engine = Engine;
                string savedName = choice.StoredName;
                // The save writes the own sibling of an original's name, which stays untouched
                // (own-formats.md 4.2). A throwing exit continuation warns nothing and runs once.
                bool hasExited = false;
                try
                {
                    if (choice.IsCampaign)
                    {
                        engine.SaveCampaign(FileBoundary.WriteName(choice.StoredName));
                    }
                    else
                    {
                        engine.SaveHsm(FileBoundary.WriteName(choice.StoredName), progress: null, profile: GameProfile.WorldMap);
                    }

                    engine.StrategicMap.ExecuteExitGame();
                    hasExited = true;
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CouldNotSaveFormat), arguments: [RtlHost.Files.HostPath(savedName)]);
                    engine.StrategicMap.ShowWarning(format);
                }

                InvokeExitCallback(hasExited);
            }
        }
        else
        {
            if (log.PressedButton == PressedEventLogButton.No)
            {
                Engine.StrategicMap.ExecuteExitGame();
                InvokeExitCallback(hasExited: true);
            }
            else
            {
                // A question that closes without an answer counts as Cancel (deviations.md section 164).
                InvokeExitCallback(hasExited: false);
            }
        }
    }

    // PlayerC.PAS:372
    public void ExitNetworkGameCallback(MessageEventLog log)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (log.PressedButton == PressedEventLogButton.Yes && (strategicMap.PlayMode == PlayMode.Simultaneous || strategicMap.CurrentPlayer == strategicMap.SeatedPlayer))
        {
            // The token owns the exit from here on. A waiting exit that stays set blocks the next one.
            WaitingExit? waiting = _waitingExit;
            _waitingExit = null;
            TerminatePlayerTokenEvent tokenEvent = new(null)
            {
                Holder = CreationHolder(),
                Player = strategicMap.SeatedPlayer,
                ExitCallback = waiting?.Callback,
                ExitMode = waiting?.Mode ?? ExitGameMode.Exit,
            };
            TokenControl tokenEventControl = strategicMap.TokenManager.GetTokenControl(strategicMap.SeatedPlayer);
            tokenEventControl.AddEvent(tokenEvent);
        }
        else
        {
            InvokeExitCallback(hasExited: false);
        }
    }

    // PlayerC.PAS:471
    public void PasswordTryAgainCallback(MessageEventLog log)
    {
        if (log.PressedButton == PressedEventLogButton.Yes)
        {
            PasswordEventLog passwordLog = new(null, holder: CreationHolder());
            Engine.StrategicMap.TriggerTypedExecuteEventLog(passwordLog, isImmediate: false, done: ValidatePasswordCallback);
        }
        else
        {
            PasswordFailed();
        }
    }

    // PlayerC.PAS:484
    public void ValidatePasswordCallback(PasswordEventLog log)
    {
        string password = AbilityRules.Encode(log.Password);
        if (log.PressedButton != PressedEventLogButton.Ok || password != _password)
        {
            MessageEventLog messageLog = new(null, holder: CreationHolder())
            {
                Title = AbilityRules.TranslateResourceString(Engine, text: GameText.WarningText),
                Buttons = MessageEventLogButtons.YesNo,
            };
            string passwordFailed = AbilityRules.TranslateResourceString(Engine, text: s_passwordFailedText);
            messageLog.Message.Text = passwordFailed;
            _ = messageLog.Message.Add("");
            string translatedText = AbilityRules.TranslateResourceString(Engine, text: s_doYouWantToTryAgainText);
            _ = messageLog.Message.Add(translatedText);
            Engine.StrategicMap.TriggerTypedExecuteEventLog(messageLog, isImmediate: false, done: PasswordTryAgainCallback);
        }
        else
        {
            PasswordValidated();
        }
    }

    // PlayerC.PAS:504
    public void ValidatePassword(string password)
    {
        if (Engine.StrategicMap.SeatedPlayer is not null)
        {
            SetSeatedPlayer(null);
        }

        _password = password;
        PasswordEventLog log = new(null, holder: CreationHolder());
        Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ValidatePasswordCallback);
    }

    // PlayerC.PAS:551
    public void PlayerDisconnected(PlayerId? player)
    {
        if (_disconnectedPlayers.FindIndex(disconnected => disconnected.PlayerIndex == PlayerIdExtensions.ToOriginal(player)) == -1)
        {
            _disconnectedPlayers.Add(new DisconnectedPlayer(PlayerIdExtensions.ToOriginal(player), FramesLeft: DisconnectedPlayerFrameLimit));
        }
    }

    private static readonly string s_newDayFormat = "Day %d dawns";
    private static readonly string s_turnLimitReachedText = "Sorry, turn limit reached!";
    private static readonly string s_confirmText = "Confirm";
    private static readonly string s_yourAboutToExitMultiPlayerGameText = "You're about to exit a multi-player game!";
    private static readonly string s_doYouWantToContinueExitingText = "Do you want to continue exiting?";
    private static readonly string s_pleaseWaitTillItIsYourTurnText = "Please, wait till it is your turn.";
    private static readonly string s_saveGameFormat = "Save game to %s?";
    private static readonly string s_doYouWantToSaveThisGameText = "Do you want to save this game?";
    private static readonly string s_passwordFailedText = "Password failed!";
    private static readonly string s_doYouWantToTryAgainText = "Do you want to try again?";
}

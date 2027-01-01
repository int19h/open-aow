// Translated from AoWE.pas.

using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Commands;

// combat mode, combat type, ignore defenders
public partial class ArmyCombatMoveTokenEvent(CustomNode? owner) : MoveArmyTokenEvent(owner)
{
    public new const int ClassId = 135_426;

    private ArmyCombatMoveTokenEventMode _combatMode;
    private CombatType _combatType;
    private bool _ignoreDefenders;

    // The hot-seat callback releases this lock. A second call finds it gone.
    private GameOverEventLock? _hotSeatGameOverLock;

    // MoveT.PAS:2513
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        _combatType = persister.Enum("CombatType", value: _combatType);
    }

    /// <summary>Answers the question for the kind of battle before the units arrive, so no window asks.</summary>
    internal void ChooseCombatType(CombatType combatType) => _combatType = combatType;

    // MoveT.PAS:3085
    public override MoveStatus ProcessMove()
    {
        // { Retain Result assignment and place combat execution first. }
        MoveStatus result = MoveStatus.Moving;
        if (_combatMode == ArmyCombatMoveTokenEventMode.RestoringHotSeat)
        {
            return MoveStatus.Moving;
        }

        if (_combatMode == ArmyCombatMoveTokenEventMode.SetupHotSeat)
        {
            return MoveStatus.Moving;
        }
        else
        {
            if (_combatMode == ArmyCombatMoveTokenEventMode.CancelCombat)
            {
                return MoveStatus.Done;
            }
            else
            {
                if (_combatMode != ArmyCombatMoveTokenEventMode.RequestingCombatType)
                {
                    if (_combatMode != ArmyCombatMoveTokenEventMode.SetupReady)
                    {
                        result = base.ProcessMove();
                    }

                    if (_combatMode == ArmyCombatMoveTokenEventMode.SetupReady)
                    {
                        if (_combatType != CombatType.None)
                        {
                            ExecuteCombat();
                            return ArmyHexSpriteOrNull is null ? MoveStatus.Done : MoveStatus.Moving;
                        }
                        else
                        {
                            return MoveStatus.Done;
                        }
                    }
                }
            }
        }

        return result;
    }

    // MoveT.PAS:3030
    public override bool Animating()
    {
        if (MoveIndex == 1 && _combatMode != ArmyCombatMoveTokenEventMode.CombatExecuted)
        {
            if (ArmyHexSprite.GetMoveStatus() is { } status)
            {
                MapField field = GetMapField(Path[MoveIndex - 1].Location);
                return field.GetPlayer() is not null ? status < 50 : status < 100;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return base.Animating();
        }
    }

    // MoveT.PAS:3046
    public override bool CanMoveNext()
    {
        if (MoveIndex == 1)
        {
            // { Evaluate the field without retaining a second reference. }
            sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetMapField(Path[0].Location).GetPlayer());
            if (PlayerIdExtensions.ToOriginal(ArmyHexSprite.Army.Player) != defenderPlayerNumber)
            {
                // A guard. ExecuteCombat takes the units of the army on the hex into the battle. On the start hex these
                // are the units that stay behind. No path attacks from the hex of an ally (deviations.md section 220).
                bool canFight = GateSwitches.EmulateOriginalBugs || defenderPlayerNumber == -1 || Path.Count == 2 || GetNoneMovingArmyHexSprite(GetMapField(Path[1].Location)) is not { } restingArmyHexSprite || CanJoin(restingArmyHexSprite);
                return canFight && Engine.StrategicMap.Players[ArmyHexSprite.Army.Player].GameOverStatus == GameOverStatus.None;
            }
        }

        return base.CanMoveNext();
    }

    // MoveT.PAS:3061
    public override MoveStatus ExecuteMove()
    {
        if (MoveIndex == 1 && _combatMode == ArmyCombatMoveTokenEventMode.Moving)
        {
            MapField field = GetMapField(Path[0].Location);
            sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
            if (defenderPlayerNumber != -1 && defenderPlayerNumber != PlayerIdExtensions.ToOriginal(ArmyHexSprite.Army.Player) && !_ignoreDefenders)
            {
                int direction = GetDirection(MoveIndex + 1);
                if (direction == 0)
                {
                    direction = GetHexDirection(MoveIndex + 1);
                }

                if (direction is > 0 and <= HexGeometry.NeighborCount)
                {
                    ArmyHexSprite.SetDirection(direction.TruncateToByte());
                }
                else
                {
                    ArmyHexSprite.SetDirection(0);
                }

                SetupCombat();
                return MoveStatus.Moving;
            }
            else
            {
                return base.ExecuteMove();
            }
        }
        else
        {
            return base.ExecuteMove();
        }
    }

    // MoveT.PAS:2504
    public override bool Setup(ArmyHexSprite armyHexSprite, TroopSelection units, MovePath path, ArmyMoveModes mode)
    {
        bool result = base.Setup(armyHexSprite, units, path, mode);
        if (result && armyHexSprite.Army.Player == TargetPlayer)
        {
            result = false;
        }

        bool isFriendlyTarget = result && PlayerIdExtensions.ToOriginal(armyHexSprite.Army.Player) > 0 && PlayerIdExtensions.ToOriginal(TargetPlayer) > 0;
        if (isFriendlyTarget)
        {
            DiplomaticRelation diplomaticRelation = Engine.StrategicMap.Players[armyHexSprite.Army.Player].DiplomaticRelations.GetDiplomaticRelation(TargetPlayer);
            isFriendlyTarget = diplomaticRelation.HasTreaty;
        }

        return !isFriendlyTarget && result;
    }

    // MoveT.PAS:2525
    public void RequestCombatTypeCallback(CombatTypeRequestEventLog request)
    {
        _combatType = request.CombatType;
        if (request.CreateNewMove)
        {
            SendCombatAnswer(request.AttackerPlayer, isBattleWanted: _combatType != CombatType.None);
            if (_combatType != CombatType.None)
            {
                // The request that starts a new move names its army.
                (ArmyHexSprite Sprite, TroopSelection Selection)? army = request.ArmyId!.RetrieveArmyUnits();
                ArmyHexSprite = army?.Sprite;
                SelectedUnits = army?.Selection ?? default;
                if (ArmyHexSprite is not null)
                {
                    while (Path.Count > 2)
                    {
                        Path.Delete(2);
                    }

                    if (Path.Count == 2)
                    {
                        Path.List[1] = Path.List[1] with { MoveCost = 0 };
                    }

                    ArmyCombatMoveTokenEvent? move = ArmyHexSprite.CreateArmyCombatMoveTokenEvent(ArmyHexSprite, units: SelectedUnits, path: Path, mode: ArmyMoveModes.None);
                    if (move is not null)
                    {
                        // { created combat move }
                        move._combatType = request.CombatType;
                        StrategicMap engineStrategicMap = Engine.StrategicMap;
                        engineStrategicMap.TokenManager.GetTokenControl(engineStrategicMap.SeatedPlayer).AddEvent(move);
                    }
                    else
                    {
                        Engine.OutputDebugString("Cannot create CombatMoveTE");
                    }
                }
            }
        }
        else
        {
            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
        }
    }

    // Tells every player that the request is over. The original sends nothing after Cancel in classic turns
    // (docs/specs/deviations.md section 210).
    private void SendCombatAnswer(PlayerId? attackingPlayer, bool isBattleWanted)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        CombatFlowControlTokenEvent flow = new(null)
        {
            Holder = CreationHolder(),
            Mode = CombatFlowControlModes.UnlockAIExecutor | CombatFlowControlModes.EnableTurnTimer,
        };
        if (isBattleWanted)
        {
            flow.Mode |= CombatFlowControlModes.ActivateTacticalBattle;
        }

        if (strategicMap.PlayMode == PlayMode.Simultaneous)
        {
            flow.Mode |= CombatFlowControlModes.SetAutoSwitch;
        }

        flow.Player = PlayerIdExtensions.ToOriginal(attackingPlayer);
        strategicMap.TokenManager.GetTokenControl(strategicMap.SeatedPlayer).AddEvent(flow);
    }

    // MoveT.PAS:2568
    public void RestoreHotSeatMode()
    {
        Engine.StrategicMap.SetSeatedPlayer(null);
        StrategicMap strategicMap = Engine.StrategicMap;
        NewTurnEventLog log = new(null, holder: CreationHolder())
        {
            TurnPlayer = strategicMap.CurrentPlayer,
            Mode = NewTurnEventLogMode.Dialog,
            DialogStyle = NewTurnEventLogDialogStyles.None,
        };
        if (strategicMap.CurrentPlayer == PlayerId.Independent)
        {
            log.Text = AbilityRules.TranslateResourceString(Engine, text: GameText.IndependentsAreMovingText);
        }
        else
        {
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            string name = engineStrategicMap.Players[engineStrategicMap.CurrentPlayer].GetName();
            log.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.PlayerIsMovingFormat), arguments: [name]);
        }

        Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: true, done: null);
    }

    // MoveT.PAS:2584. A second call finds the holder gone, so it does not unlock again.
    public void RestoreHotSeatModeCallback(EventLog log)
    {
        GameOverEventLock? held = _hotSeatGameOverLock;
        if (held is null)
        {
            return;
        }

        _hotSeatGameOverLock = null;
        StrategicMap strategicMap = Engine.StrategicMap;
        strategicMap.SynchronizeBegin();
        try
        {
            RestoreHotSeatMode();
        }
        finally
        {
            // A throw from the restore still returns both locks and ends the synchronized section.
            try
            {
                strategicMap.AIExecutor.Unlock();
            }
            finally
            {
                try
                {
                    TeardownSequence.RunRelease(name: "hot seat game over", release: held.Dispose);
                }
                finally
                {
                    strategicMap.SynchronizeEnd();
                }
            }
        }

        _combatMode = ArmyCombatMoveTokenEventMode.Moving;
    }

    // MoveT.PAS:2594
    public void ShowHotSeatPlayerCallback(NewTurnEventLog log)
    {
        Engine.StrategicMap.SetSeatedPlayer(log.TurnPlayer);
        if (_combatMode == ArmyCombatMoveTokenEventMode.SetupHotSeat)
        {
            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
        }
    }

    // MoveT.PAS:2600
    public void SetupCombat()
    {
        MapField field = GetMapField(Path[0].Location);
        if (_combatType == CombatType.None)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (strategicMap.RequestCombatType && strategicMap.ConnectionType == PlayerConnectionType.Local)
            {
                if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysFastBattle)
                {
                    _combatType = CombatType.Fast;
                    _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                }
                else
                {
                    if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysTacticalBattle)
                    {
                        bool isHumanInvolved = strategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human;
                        if (!isHumanInvolved)
                        {
                            bool isDefenderHuman = PlayerIdExtensions.ToOriginal(field.GetPlayer()) > 0;
                            if (isDefenderHuman)
                            {
                                sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                                isDefenderHuman = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType == PlayerType.Human;
                            }

                            isHumanInvolved = isDefenderHuman;
                        }

                        if (isHumanInvolved)
                        {
                            _combatType = CombatType.Tactical;
                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                        }
                        else
                        {
                            _combatType = CombatType.Fast;
                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                        }
                    }
                    else
                    {
                        // { Set the mode in both branches, as in the original. }
                        _combatMode = ArmyCombatMoveTokenEventMode.RequestingCombatType;
                    }
                }
            }
            else
            {
                StrategicMap engineStrategicMap = Engine.StrategicMap;
                if (engineStrategicMap.ConnectionType == PlayerConnectionType.Local && ((!engineStrategicMap.RequestCombatType && engineStrategicMap.Players.HumanPlayers.Count == 1) || (engineStrategicMap.RequestCombatType && engineStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human)))
                {
                    if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysFastBattle)
                    {
                        _combatType = CombatType.Fast;
                        _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                    }
                    else
                    {
                        if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysTacticalBattle)
                        {
                            bool isHumanInvolved = engineStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human;
                            if (!isHumanInvolved)
                            {
                                bool isDefenderHuman = PlayerIdExtensions.ToOriginal(field.GetPlayer()) > 0;
                                if (isDefenderHuman)
                                {
                                    sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                                    isDefenderHuman = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType == PlayerType.Human;
                                }

                                isHumanInvolved = isDefenderHuman;
                            }

                            if (isHumanInvolved)
                            {
                                _combatType = CombatType.Tactical;
                                _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                            }
                            else
                            {
                                _combatType = CombatType.Fast;
                                _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                            }
                        }
                        else
                        {
                            // { Set the mode in both branches, as in the original. }
                            _combatMode = ArmyCombatMoveTokenEventMode.RequestingCombatType;
                        }
                    }
                }
                else
                {
                    StrategicMap getPlayersStrategicMap = Engine.StrategicMap;
                    bool isComputerDefending = getPlayersStrategicMap.ConnectionType == PlayerConnectionType.Email && getPlayersStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human && PlayerIdExtensions.ToOriginal(field.GetPlayer()) >= 0;
                    if (isComputerDefending)
                    {
                        sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                        isComputerDefending = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType != PlayerType.Human;
                    }

                    if (isComputerDefending)
                    {
                        if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysFastBattle)
                        {
                            _combatType = CombatType.Fast;
                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                        }
                        else
                        {
                            if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysTacticalBattle)
                            {
                                bool isHumanInvolved = Engine.StrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human;
                                if (!isHumanInvolved)
                                {
                                    bool isDefenderHuman = PlayerIdExtensions.ToOriginal(field.GetPlayer()) > 0;
                                    if (isDefenderHuman)
                                    {
                                        sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                                        isDefenderHuman = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType == PlayerType.Human;
                                    }

                                    isHumanInvolved = isDefenderHuman;
                                }

                                if (isHumanInvolved)
                                {
                                    _combatType = CombatType.Tactical;
                                    _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                                }
                                else
                                {
                                    _combatType = CombatType.Fast;
                                    _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                                }
                            }
                            else
                            {
                                // { Set the mode in both branches, as in the original. }
                                _combatMode = ArmyCombatMoveTokenEventMode.RequestingCombatType;
                            }
                        }
                    }
                    else
                    {
                        // { Original tests connection type here, not play mode. }
                        StrategicMap connectionTypeStrategicMap = Engine.StrategicMap;
                        if (connectionTypeStrategicMap.ConnectionType == PlayerConnectionType.Network)
                        {
                            bool isHumanInvolved = connectionTypeStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human;
                            if (!isHumanInvolved)
                            {
                                bool isDefenderHuman = PlayerIdExtensions.ToOriginal(field.GetPlayer()) > 0;
                                if (isDefenderHuman)
                                {
                                    sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                                    isDefenderHuman = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType == PlayerType.Human;
                                }

                                isHumanInvolved = isDefenderHuman;
                            }

                            if (isHumanInvolved)
                            {
                                StrategicMap victoryModeStrategicMap = Engine.StrategicMap;
                                switch (victoryModeStrategicMap.VictoryMode)
                                {
                                    case TacticalCombatAvailability.Never:
                                        _combatType = CombatType.Fast;
                                        _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                                        break;
                                    case TacticalCombatAvailability.Always:
                                        _combatMode = ArmyCombatMoveTokenEventMode.RequestingCombatType;
                                        break;
                                    case TacticalCombatAvailability.BetweenHumans:
                                        bool isDefenderHuman = victoryModeStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human && PlayerIdExtensions.ToOriginal(field.GetPlayer()) > 0;
                                        if (isDefenderHuman)
                                        {
                                            sbyte defenderPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                                            isDefenderHuman = Engine.StrategicMap.Players[defenderPlayerNumber].PlayerType == PlayerType.Human;
                                        }

                                        if (isDefenderHuman)
                                        {
                                            _combatMode = ArmyCombatMoveTokenEventMode.RequestingCombatType;
                                        }
                                        else
                                        {
                                            _combatType = CombatType.Fast;
                                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                                        }

                                        break;
                                    default:
                                        {
                                            // { The original tests the always-available case before the human-only case. }
                                            _combatType = CombatType.Fast;
                                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                                        }

                                        break;
                                }
                            }
                            else
                            {
                                _combatType = CombatType.Fast;
                                _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                            }
                        }
                        else
                        {
                            _combatType = CombatType.Fast;
                            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
                        }
                    }
                }
            }
        }
        else
        {
            _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
        }

        if (_combatMode == ArmyCombatMoveTokenEventMode.RequestingCombatType || (_combatType == CombatType.Tactical && _combatMode == ArmyCombatMoveTokenEventMode.SetupReady))
        {
            (bool areDefendersAvailable, bool isAnyHumanInvolved) = ProbeCombatParties();
            if (!areDefendersAvailable || !isAnyHumanInvolved)
            {
                _combatType = CombatType.Fast;
                _combatMode = ArmyCombatMoveTokenEventMode.SetupReady;
            }
        }

        // { Original uses connection type here too. }
        CombatTypeRequestEventLog request;
        StrategicMap disableTurnTimerStrategicMap = Engine.StrategicMap;
        if (disableTurnTimerStrategicMap.ConnectionType == PlayerConnectionType.Network && _combatMode == ArmyCombatMoveTokenEventMode.RequestingCombatType)
        {
            PlayerId? attackingPlayer = ArmyHexSprite.Army.Player;
            sbyte decidingPlayerNumber = disableTurnTimerStrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType == PlayerType.Human
                ? (sbyte)PlayerIdExtensions.ToOriginal(ArmyHexSprite.Army.Player) : (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());

            StrategicMap localStrategicMap = Engine.StrategicMap;
            if (localStrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(decidingPlayerNumber)).Local())
            {
                localStrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(decidingPlayerNumber)).ClearEvents();
            }

            disableTurnTimerStrategicMap.OpenCombatRequest(decidingPlayer: PlayerId.FromOriginal(decidingPlayerNumber), attackingPlayer: attackingPlayer);
            if (PlayerIdExtensions.ToOriginal(Engine.StrategicMap.SeatedPlayer) == decidingPlayerNumber)
            {
                try
                {
                    request = new CombatTypeRequestEventLog(null, holder: CreationHolder())
                    {
                        AttackerPlayer = ArmyHexSprite.Army.Player,
                        DefenderPlayer = field.GetPlayer(),
                        Location = new MapCoordinate((sbyte)field.HexX, (sbyte)field.HexY, (sbyte)field.HexLevel),
                        TokenEvent = this,
                        CreateNewMove = true,
                        ArmyId = ArmyHexSprite.Army.CreateId(SelectedUnits),
                    };
                    if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.Choose)
                    {
                        StrategicMap toOriginalStrategicMap = Engine.StrategicMap;
                        if (toOriginalStrategicMap.SeatedPlayer != request.AttackerPlayer)
                        {
                            int hexLevel = ArmyHexSprite.HexLevel;
                            int hexY = ArmyHexSprite.HexY;
                            int hexX = ArmyHexSprite.HexX;
                            toOriginalStrategicMap.CenterViewTo(hexX, hexY, hexLevel);
                        }

                        FinishMove();
                        ArmyHexSprite = null;
                        Engine.StrategicMap.TriggerTypedExecuteEventLog(request, isImmediate: false, done: RequestCombatTypeCallback);
                    }
                    else
                    {
                        FinishMove();
                        ArmyHexSprite = null;
                        if (Engine.Registry.ReadCombatResolveMode() == GameSettings.CombatResolveMode.AlwaysTacticalBattle)
                        {
                            request.Select(CombatType.Tactical);
                        }
                        else
                        {
                            request.Select(CombatType.Fast);
                        }

                        RequestCombatTypeCallback(request);
                    }
                }
                catch
                {
                    // This player gets no window. The other players go on as after Cancel.
                    TeardownSequence.RunRelease(name: "combat answer", release: () => SendCombatAnswer(attackingPlayer, isBattleWanted: false));
                    throw;
                }
            }
            else
            {
                FinishMove();
                ArmyHexSprite = null;
            }

            _combatMode = ArmyCombatMoveTokenEventMode.CancelCombat;
        }

        NewTurnEventLog log;
        if (_combatMode == ArmyCombatMoveTokenEventMode.RequestingCombatType && Engine.StrategicMap.RequestCombatType && Engine.StrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType != PlayerType.Human)
        {
            log = new NewTurnEventLog(null, holder: CreationHolder())
            {
                TurnPlayer = field.GetPlayer(),
                Mode = NewTurnEventLogMode.Dialog,
                DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                Text = AbilityRules.TranslateResourceString(Engine, text: s_youAreBeingAttackedText),
            };
            Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ShowHotSeatPlayerCallback);
        }
        else
        {
            if (_combatMode == ArmyCombatMoveTokenEventMode.SetupReady && _combatType == CombatType.Tactical && Engine.StrategicMap.RequestCombatType && Engine.StrategicMap.Players[ArmyHexSprite.Army.Player].PlayerType != PlayerType.Human)
            {
                _combatMode = ArmyCombatMoveTokenEventMode.SetupHotSeat;
                log = new NewTurnEventLog(null, holder: CreationHolder())
                {
                    TurnPlayer = field.GetPlayer(),
                    Mode = NewTurnEventLogMode.Dialog,
                    DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                    Text = AbilityRules.TranslateResourceString(Engine, text: s_youAreBeingAttackedText),
                };
                Engine.StrategicMap.TriggerTypedExecuteEventLog(log, isImmediate: false, done: ShowHotSeatPlayerCallback);
            }
        }

        if (_combatMode == ArmyCombatMoveTokenEventMode.RequestingCombatType)
        {
            ArmyHexSprite.PauseMove();
            request = new CombatTypeRequestEventLog(null, holder: CreationHolder())
            {
                AttackerPlayer = ArmyHexSprite.Army.Player,
                DefenderPlayer = field.GetPlayer(),
                Location = new MapCoordinate((sbyte)field.HexX, (sbyte)field.HexY, (sbyte)field.HexLevel),
            };
            StrategicMap centerViewToStrategicMap = Engine.StrategicMap;
            if (centerViewToStrategicMap.SeatedPlayer != request.AttackerPlayer)
            {
                int hexLevel = ArmyHexSprite.HexLevel;
                int hexY = ArmyHexSprite.HexY;
                int hexX = ArmyHexSprite.HexX;
                centerViewToStrategicMap.CenterViewTo(hexX, hexY, hexLevel);
            }

            Engine.StrategicMap.TriggerTypedExecuteEventLog(request, isImmediate: false, done: RequestCombatTypeCallback);
        }
    }

    // MoveT.PAS:2696. The probe fills the parties the same way ExecuteCombat does next.
    // An empty walled city has no defender-side object, so the caller stores a fast battle.
    // PlayerTypeInvolved runs only when a defender is present, matching the original test.
    internal (bool DefendersAvailable, bool HumanInvolved) ProbeCombatParties()
    {
        Battle battle = new(null) { Holder = CreationHolder() };
        try
        {
            MapField field = GetMapField(Path[0].Location);
            PathStep destination = Path[0];
            int attackerX = ArmyHexSprite.HexX;
            int attackerY = ArmyHexSprite.HexY;
            int attackerMapLevel = ArmyHexSprite.HexLevel;
            PlayerId? defenderPlayer = field.GetPlayer();
            int defenderRelation = field.GetIndependentRelation();
            _ = battle.Setup(
                ArmyHexSprite.Army.Player,
                attackerRelation: ((sbyte)ArmyHexSprite.Army.IndependentRelation).TruncateToByte(),
                attackerX: attackerX,
                attackerY: attackerY,
                attackerMapLevel: attackerMapLevel,
                defenderPlayer: defenderPlayer,
                defenderRelation: defenderRelation,
                x: destination.Location.X,
                y: destination.Location.Y,
                mapLevel: destination.Location.MapLevel,
                logActions: false);
            if (field.Ask<City, bool>((city, visit) => city.InitializeCombat(battle, attacker: ArmyHexSprite, visit: visit)) is null)
            {
                battle.InitializeDefaultArmies(ArmyHexSprite.Army, attackerX, attackerY, mapLevel: attackerMapLevel);
            }

            bool areDefendersAvailable = battle.DefendersAvailable();
            bool isHumanInvolved = areDefendersAvailable && battle.PlayerTypeInvolved(PlayerTypes.Human);
            return (areDefendersAvailable, isHumanInvolved);
        }
        finally
        {
            battle.Dispose();
        }
    }

    // MoveT.PAS:2801
    public void CombatExecuted(Battle combat)
    {
        if (combat is not FastBattle)
        {
            ArmyHexSprite? armyHexSprite;
            if (combat.CombatResult == CombatResult.Victory)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                armyHexSprite = strategicMap.MapContainer.GetField(combat.CombatData.AttackerLocation.X, combat.CombatData.AttackerLocation.Y, combat.CombatData.AttackerLocation.MapLevel).FindArmyHexSprite();
                if (armyHexSprite is not null)
                {
                    Army? army = armyHexSprite.Army;
                    List<Troop> selected = [];
                    for (int i = army.Units.Count - 1; i >= 0; i--)
                    {
                        if (army.Units[i].UnitStatus.Contains(UnitStatuses.Moving))
                        {
                            Troop? troop = army.Units[i];
                            selected.Add(troop);
                            army.Units[i].UnitStatus = troop.UnitStatus & ~UnitStatuses.Moving;
                        }
                    }

                    TroopSelection selection = TroopSelection.Of(army.Units, selected: selected);
                    if (!selection.IsEmpty)
                    {
                        MapField field = strategicMap.MapContainer.GetField(combat.CombatData.Location.X, combat.CombatData.Location.Y, combat.CombatData.Location.MapLevel);
                        MoveArmyTokenEvent? move;
                        if (field.GetPlayer() == armyHexSprite.Army.Player)
                        {
                            move = CreateArmyMoveMapCoordinateTokenEvent(armyHexSprite, units: selection, combat.CombatData.Location.X, combat.CombatData.Location.Y, mapLevel: combat.CombatData.Location.MapLevel, action: MoveAction.Normal);
                        }
                        else if (!GateSwitches.EmulateOriginalBugs && field.FindArmyHexSprite() is not null)
                        {
                            // A unit that an ally took stands there, and the winners stay (deviations.md section 220).
                            move = null;
                        }
                        else
                        {
                            ArmyCombatMoveTokenEvent? combatMove = CreateCombatMoveMapCoordinateTokenEvent(armyHexSprite, units: selection, x: combat.CombatData.Location.X, y: combat.CombatData.Location.Y, mapLevel: combat.CombatData.Location.MapLevel);
                            combatMove?._ignoreDefenders = true;

                            move = combatMove;
                        }

                        if (move is not null)
                        {
                            Engine.StrategicMap.TokenManager.TokenExecutor.AddSystemEvent(move);
                        }
                    }
                }
            }
            else
            {
                StrategicMap engineStrategicMap = Engine.StrategicMap;
                armyHexSprite = engineStrategicMap.MapContainer.GetField(combat.CombatData.AttackerLocation.X, combat.CombatData.AttackerLocation.Y, combat.CombatData.AttackerLocation.MapLevel).FindArmyHexSprite();
                if (armyHexSprite is not null)
                {
                    foreach (Troop? troop in armyHexSprite.Army.Units.Reverse())
                    {
                        troop.UnitStatus &= ~UnitStatuses.Moving;
                    }

                    if (armyHexSprite.Army.Player == engineStrategicMap.SeatedPlayer)
                    {
                        engineStrategicMap.SelectedArmy.Select(armyHexSprite);
                    }
                }
            }

            StrategicMap toOriginalStrategicMap = Engine.StrategicMap;
            if (toOriginalStrategicMap.RequestCombatType && combat.CombatData.Players.GetPlayers(combat.CombatData.AttackerPlayer).Player != toOriginalStrategicMap.SeatedPlayer)
            {
                RestoreHotSeatMode();
            }

            Engine.StrategicMap.SynchronizeBegin();
            try
            {
                // The battle creates its logbook in its constructor.
                DistributeCombatEvent(combat.Logbook, execute: false);
            }
            finally
            {
                Engine.StrategicMap.SynchronizeEnd();
            }
        }
    }

    private static readonly string s_youAreBeingAttackedText = "You're being attacked!";

    private static void DistributeCombatEvent(CombatLogbook logbook, bool execute)
    {
        CombatData finalData = logbook.FinalData;
        int playerNumber = 1;
        for (int lastPlayerNumber = logbook.Engine.StrategicMap.Players.Count - 1; playerNumber <= lastPlayerNumber; playerNumber++)
        {
            if (logbook.Engine.StrategicMap.VisibleForPlayer(finalData.Location.X, finalData.Location.Y, finalData.Location.MapLevel, player: PlayerId.FromOriginal((sbyte)playerNumber)) || logbook.InitialData.Players.IndexOfPlayer(PlayerId.FromInt32(playerNumber)) is not null)
            {
                CombatEventLog combatEventLog = new(null, holder: logbook);
                combatEventLog.SetCombatLogbook(logbook);
                EventLogbook playerLogbook = logbook.Engine.StrategicMap.Players[playerNumber].EventLogbook;
                playerLogbook.AddEvent(combatEventLog);
                if (execute && playerNumber == PlayerIdExtensions.ToOriginal(logbook.Engine.StrategicMap.SeatedPlayer) && logbook.Engine.StrategicMap.Players[playerNumber].PlayerType == PlayerType.Human && logbook.FinalData.CombatResult != (int)CombatResult.NoDefenders)
                {
                    _ = combatEventLog.Execute(isImmediate: false, trigger: ExecuteTrigger.Event, done: null);
                }
            }
        }
    }

    private static MoveArmyTokenEvent? CreateArmyMoveMapCoordinateTokenEvent(ArmyHexSprite armyHexSprite, TroopSelection units, int x, int y, int mapLevel, MoveAction action)
    {
        using MoveControlSettings moveControlSettings = CreateMoveControlSettings(armyHexSprite, units: units, x: x, y: y, mapLevel: mapLevel);
        return moveControlSettings.Path.Count == 0 ? null : ArmyHexSprite.CreateArmyMoveTokenEvent(armyHexSprite, units: units, path: moveControlSettings.Path, action: action, mode: ArmyMoveModes.None);
    }

    private static ArmyCombatMoveTokenEvent? CreateCombatMoveMapCoordinateTokenEvent(ArmyHexSprite armyHexSprite, TroopSelection units, int x, int y, int mapLevel)
    {
        using MoveControlSettings moveControlSettings = CreateMoveControlSettings(armyHexSprite, units: units, x: x, y: y, mapLevel: mapLevel);
        return moveControlSettings.Path.Count == 0 ? null : ArmyHexSprite.CreateArmyCombatMoveTokenEvent(armyHexSprite, units: units, path: moveControlSettings.Path, mode: ArmyMoveModes.None);
    }

    private static MoveControlSettings CreateMoveControlSettings(ArmyHexSprite armyHexSprite, TroopSelection units, int x, int y, int mapLevel)
    {
        MoveControlSettings settings = new(null) { Holder = armyHexSprite };
        int hexLevel = armyHexSprite.HexLevel;
        int hexY = armyHexSprite.HexY;
        settings.SetSourcePosition(armyHexSprite.HexX, hexY, hexLevel);
        settings.Player = armyHexSprite.Army.Player;
        settings.ArmyHexSprite = armyHexSprite;
        settings.SelectedUnits = units;
        settings.SetDestinationPosition(x, y, mapLevel);
        _ = settings.MovePointTable;
        MovePointTable movePointTable = armyHexSprite.Army.CreateMovePointTable(units);
        settings.MovePointTable = movePointTable;
        armyHexSprite.Engine.StrategicMap.MoveControl.ProcessMove(settings);

        return settings;
    }
}

public enum ArmyCombatMoveTokenEventMode : byte
{
    Moving = 0, RequestingCombatType = 1, SetupReady = 2, CombatExecuted = 3, CancelCombat = 4, SetupHotSeat = 5, RestoringHotSeat = 6
}

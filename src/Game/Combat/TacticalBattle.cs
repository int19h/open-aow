// Translated from AoWTC.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.Net;

using Aow.Game.Session;

using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Combat;

// Inherited combat layout. HostPlayer
public sealed partial class TacticalBattle(CustomNode? owner) : Battle(owner)
{
    // AoWTC.pas:5081
    public new const int ClassId = 2_228_496;

    public sbyte HostPlayer { get; private set; }

    // AoWTC.pas:5086
    public override CombatUnit CreateCombatUnit() => new TacticalBattleUnit(null) { Holder = CreationHolder() };

    // AoWTC.pas:5157
    public override CombatPlayer CreateCombatPlayer() => new TacticalBattlePlayer(null) { Holder = CreationHolder() };

    // AoWTC.pas:5097
    public override void Initialize()
    {
        base.Initialize();
        CombatData.TurnOrder.Clear();
        CombatData.TurnOrder.Add(CombatPlayerId.FromInt32(CombatData.AttackerPlayer));
        HostPlayer = -1;
        StrategicMap strategicMap = GetEngine().StrategicMap;
        for (int playerIndex = 0, last = strategicMap.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
        {
            if (HostPlayer == -1)
            {
                if (strategicMap.Players.GetPlayers(playerIndex).PlayerType == PlayerType.Human)
                {
                    if (strategicMap.Players.GetPlayers(playerIndex).Status != PlayerStatus.Terminated)
                    {
                        HostPlayer = (sbyte)playerIndex;
                    }
                }
            }
        }

        for (int playerIndex = 0, last = CombatData.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
        {
            if (!CombatData.TurnOrder.Contains(CombatPlayerId.FromInt32(playerIndex)))
            {
                if (CombatData.Players.GetPlayers((sbyte)playerIndex).SideIndex == 0)
                {
                    CombatData.TurnOrder.Add(CombatPlayerId.FromInt32(playerIndex));
                }
            }

            CombatPlayer combatPlayer = CombatData.Players.GetPlayers((sbyte)playerIndex);
            StrategicMap engineStrategicMap = GetEngine().StrategicMap;
            if (engineStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType != PlayerType.Human)
            {
                if (engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl is RemotePlayerCommunicationControl remote)
                {
                    PlayerCommunicationSettings? hostSettings = engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(HostPlayer);
                    CombatPlayer player = CombatData.Players.GetPlayers((sbyte)playerIndex);
                    remote.SetConnectionMode(player.Player, mode: hostSettings.ConnectionMode);
                    PlayerCommunicationSettings? hostSettingsForSystemId = engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(HostPlayer);
                    CombatPlayer player2 = CombatData.Players.GetPlayers((sbyte)playerIndex);
                    remote.SetSystemId(player2.Player, hostSettingsForSystemId.SystemId);
                }
            }
        }

        for (int playerIndex = 0, last = GetEngine().StrategicMap.TokenManager.GetCount() - 1; playerIndex <= last; playerIndex++)
        {
            StrategicMap localStrategicMap = GetEngine().StrategicMap;
            if (localStrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerIndex)).Local() || localStrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerIndex)).Global())
            {
                localStrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerIndex)).ClearEvents();
            }
        }

        CombatData.TurnOrder.Add(CombatPlayerId.FromInt32(CombatData.DefenderPlayer));
        for (int playerIndex = 0, last = CombatData.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
        {
            if (!CombatData.TurnOrder.Contains(CombatPlayerId.FromInt32(playerIndex)))
            {
                if (CombatData.Players.GetPlayers((sbyte)playerIndex).SideIndex == 1)
                {
                    CombatData.TurnOrder.Add(CombatPlayerId.FromInt32(playerIndex));
                }
            }
        }

        SetLogCombatActions(1);
    }

    // AoWTC.pas:5091
    public override void Deactivate()
    {
        TeardownSequence deactivation = new();
        deactivation.Step("update the result", step: () =>
        {
            if (CombatResult != CombatResult.CannotBreachWall)
            {
                UpdateStatus();
            }
        });
        deactivation.Step("deactivate the battle", step: DeactivateBattle);
        deactivation.Finish();

        void DeactivateBattle() => base.Deactivate();
    }

    // AoWTC.pas:5145
    public bool ValidateWallCombat()
    {
        CombatSide side = Sides[(int)CombatSideIndex.Attacker];
        // Only the emulation of the original's bugs runs this, and it reads the party of the attacked hex without a test.
        bool result = CombatData.Parties.GetParty(0)!.Wall == 0;
        if (!result)
        {
            result = side.FindLastIndex(static combatObject => (combatObject.WallCombatFeatures() & (WallCombatFeatures.WallBreaching | WallCombatFeatures.WallPassing)) != WallCombatFeatures.None) != -1;
        }

        return result;
    }

    public override CombatResult Execute()
    {
        if (FindEngine()?.Hooks is { Tactical: true } hooks)
        {
            HostPlayer = 0;
            hooks.TacticalExecutions++;
        }
        CombatResult result;
        // The original refuses a walled city here with CannotBreachWall unless an attacking object can
        // breach or pass the wall (AoWTC.pas:5162-5167). Issue 415: the battle runs, because ranged attacks
        // and spells reach the defenders over the wall (docs/specs/deviations.md section 7). The gate's
        // emulation keeps the refusal.
        if (GateSwitches.EmulateOriginalBugs && !ValidateWallCombat())
        {
            SetLogCombatActions(1);
            SetLogbookHeader(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.CannotBreachWallText));
            CombatResult = CombatResult.CannotBreachWall;
            result = CombatResult;
        }
        else
        {
            if (Sides[(int)CombatSideIndex.Defender].GetCount() == Sides[(int)CombatSideIndex.Defender].ConquerCount)
            {
                SetLogCombatActions(1);
                SetLogbookHeader(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.CannotInflictDamageText));
                CombatResult = CombatResult.CannotInflictDamage;
                result = CombatResult;
            }
            else
            {
                if (Sides[(int)CombatSideIndex.Defender].GetCount() == 0)
                {
                    result = CombatResult.NoDefenders;
                }
                else
                {
                    RandomBattleMapGenerator generator = new(this);
                    CombatMap? combatMap = generator.RandomMap(this, CombatData.Location.X, CombatData.Location.Y, mapLevel: CombatData.Location.MapLevel);
                    if (combatMap is null)
                    {
                        // The tactical file was refused. The hold stays clear and the caller tears
                        // the battle down because the result is not Busy. The strategic game stays.
                        CombatResult = CombatResult.Idle;
                        result = CombatResult;
                    }
                    else
                    {
                        GetEngine().StrategicMap.TokenManager.TokenExecutor.HoldTokenControl = true;
                        StrategicMap strategicMap = GetEngine().StrategicMap;
                        bool isVisible = strategicMap.StartingGame || strategicMap.VisibleForPlayer(CombatData.Location.X, CombatData.Location.Y, CombatData.Location.MapLevel, player: strategicMap.SeatedPlayer);
                        combatMap.PlaySounds = isVisible;
                        if (!combatMap.PlaySounds)
                        {
                            for (int playerIndex = 0, last = CombatData.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
                            {
                                CombatPlayer combatPlayer = CombatData.Players.GetPlayers((sbyte)playerIndex);
                                StrategicMap engineStrategicMap = GetEngine().StrategicMap;
                                if (engineStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType == PlayerType.Human)
                                {
                                    CombatPlayer player = CombatData.Players.GetPlayers((sbyte)playerIndex);
                                    if (engineStrategicMap.Players.GetPlayers(player.Player).GetLocal())
                                    {
                                        combatMap.PlaySounds = true;
                                    }
                                }
                            }
                        }

                        combatMap.OnBattleStarted(this);
                        int seated = -1;
                        for (int playerIndex = 0, last = CombatData.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
                        {
                            if (seated == -1)
                            {
                                CombatPlayer combatPlayer = CombatData.Players.GetPlayers((sbyte)playerIndex);
                                StrategicMap getPlayersStrategicMap = GetEngine().StrategicMap;
                                if (getPlayersStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType == PlayerType.Human)
                                {
                                    CombatPlayer player = CombatData.Players.GetPlayers((sbyte)playerIndex);
                                    if (getPlayersStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(player.Player).ConnectionMode != ConnectionMode.Remote)
                                    {
                                        CombatPlayer player2 = CombatData.Players.GetPlayers((sbyte)playerIndex);
                                        if (getPlayersStrategicMap.Players.GetPlayers(player2.Player).Status != PlayerStatus.Terminated)
                                        {
                                            seated = playerIndex;
                                        }
                                    }
                                }
                            }
                        }

                        GetEngine().CombatMap.SetSeatedCombatPlayer((sbyte)seated);
                        GetEngine().CombatMap.CenterViewTo(32, 29, 0);
                        GetEngine().CombatMap.Combat.NewRound();
                        GetEngine().CombatMap.NewTurn((sbyte)CombatData.TurnOrder[0].Value);
                        result = CombatResult.Busy;
                        SetTerminatedHandler(_ => GetEngine().CombatMap.EndCombat());
                        SetLogCombatActions(1);
                    }
                }
            }
        }

        FindEngine()?.Hooks.TacticalInitialized?.Invoke();
        return result;
    }
}

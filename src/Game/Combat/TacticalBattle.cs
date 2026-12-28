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

    /// <summary>The first human player who is still in the game. His machine plays for the players that no human leads.</summary>
    public PlayerId? HostPlayer { get; private set; } = PlayerId.Independent;

    // AoWTC.pas:5086
    public override CombatUnit CreateCombatUnit() => new TacticalBattleUnit(null) { Holder = CreationHolder() };

    // AoWTC.pas:5157
    public override CombatPlayer CreateCombatPlayer() => new TacticalBattlePlayer(null) { Holder = CreationHolder() };

    // AoWTC.pas:5097
    public override void Initialize()
    {
        base.Initialize();
        CombatData.TurnOrder.Clear();
        CombatData.TurnOrder.Add(CombatData.AttackerPlayer);
        HostPlayer = null;
        StrategicMap strategicMap = GetEngine().StrategicMap;
        for (int playerIndex = 0, last = strategicMap.Players.GetCount() - 1; playerIndex <= last; playerIndex++)
        {
            if (HostPlayer is null)
            {
                if (strategicMap.Players.GetPlayers(playerIndex).PlayerType == PlayerType.Human)
                {
                    if (strategicMap.Players.GetPlayers(playerIndex).Status != PlayerStatus.Terminated)
                    {
                        HostPlayer = PlayerId.FromInt32(playerIndex);
                    }
                }
            }
        }

        foreach (CombatPlayerId id in CombatData.Players.Ids)
        {
            if (!CombatData.TurnOrder.Contains(id))
            {
                if (CombatData.Players.GetPlayers(id).SideIndex == 0)
                {
                    CombatData.TurnOrder.Add(id);
                }
            }

            CombatPlayer combatPlayer = CombatData.Players.GetPlayers(id);
            StrategicMap engineStrategicMap = GetEngine().StrategicMap;
            if (engineStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType != PlayerType.Human)
            {
                if (engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl is RemotePlayerCommunicationControl remote)
                {
                    PlayerCommunicationSettings? hostSettings = engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(PlayerIdExtensions.ToOriginal(HostPlayer));
                    remote.SetConnectionMode(PlayerIdExtensions.ToOriginal(combatPlayer.Player), mode: hostSettings.ConnectionMode);
                    PlayerCommunicationSettings? hostSettingsForSystemId = engineStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(PlayerIdExtensions.ToOriginal(HostPlayer));
                    remote.SetSystemId(PlayerIdExtensions.ToOriginal(combatPlayer.Player), hostSettingsForSystemId.SystemId);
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

        CombatData.TurnOrder.Add(CombatData.DefenderPlayer);
        foreach (CombatPlayerId id in CombatData.Players.Ids)
        {
            if (!CombatData.TurnOrder.Contains(id))
            {
                if (CombatData.Players.GetPlayers(id).SideIndex == 1)
                {
                    CombatData.TurnOrder.Add(id);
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
            HostPlayer = PlayerId.Independent;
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
                            foreach (CombatPlayerId id in CombatData.Players.Ids)
                            {
                                CombatPlayer combatPlayer = CombatData.Players.GetPlayers(id);
                                StrategicMap engineStrategicMap = GetEngine().StrategicMap;
                                if (engineStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType == PlayerType.Human)
                                {
                                    if (engineStrategicMap.Players.GetPlayers(combatPlayer.Player).GetLocal())
                                    {
                                        combatMap.PlaySounds = true;
                                    }
                                }
                            }
                        }

                        combatMap.OnBattleStarted(this);
                        CombatPlayerId? seated = null;
                        foreach (CombatPlayerId id in CombatData.Players.Ids)
                        {
                            if (seated is null)
                            {
                                CombatPlayer combatPlayer = CombatData.Players.GetPlayers(id);
                                StrategicMap getPlayersStrategicMap = GetEngine().StrategicMap;
                                if (getPlayersStrategicMap.Players.GetPlayers(combatPlayer.Player).PlayerType == PlayerType.Human)
                                {
                                    if (getPlayersStrategicMap.PlayerCommunicator.PlayerCommunicationControl.GetPlayers(PlayerIdExtensions.ToOriginal(combatPlayer.Player)).ConnectionMode != ConnectionMode.Remote)
                                    {
                                        if (getPlayersStrategicMap.Players.GetPlayers(combatPlayer.Player).Status != PlayerStatus.Terminated)
                                        {
                                            seated = id;
                                        }
                                    }
                                }
                            }
                        }

                        GetEngine().CombatMap.SetSeatedCombatPlayer(seated);
                        GetEngine().CombatMap.CenterViewTo(32, 29, 0);
                        GetEngine().CombatMap.Combat.NewRound();
                        GetEngine().CombatMap.NewTurn(CombatData.TurnOrder[0]);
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

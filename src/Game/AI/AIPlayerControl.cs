// Translated from AoWE.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI;

// player, actions, action, action index, cycles, move executer, phase, progress
public sealed partial class AIPlayerControl : EngineObject, IMapRelease
{
    private const int EarlyDefenseStrengthDays = 10;
    private const int SkirmishStartDayLimit = 5;
    private const int SkirmishGroupsPerExistingGroup = 6;
    private const int SkirmishGroupLimit = 4;
    private const int SkirmishExtraGroupDayMask = 0b0001_0000;
    private const int SkirmishFallbackGroupCount = 2;
    private const int SkirmishPriorityFactor = -10;
    private const int IdealPeaceWarDayLimit = 30;
    private const int AllianceProposalStartDayLimit = 10;
    private const int AllianceProposalCooldownDays = 8;

    // AI.pas:84
    public AIPlayerControl(CustomNode? owner) : base(owner)
    {
        Actions = new AIPlayerActionList(null) { Holder = CreationHolder() };
        MoveExecutor = new AIMoveExecutor(null) { Holder = CreationHolder() };
        _processCyclesMax = 10;
    }

    // The player sets itself in the initializer.
    public Player Player { get; init; } = null!;
    // The constructor makes it. Only a disposed control has none, and a reader that asks for that state reads the
    // nullable twin.
    [AllowNull]
    public AIPlayerActionList Actions { get; private set; }
    public AIPlayerActionList? ActionsOrNull => Actions;

    private AIPlayerAction? _action;
    private int _actionIndex;

    // The constructor makes it. Only a disposed control has none, and a reader that asks for that state reads the
    // nullable twin.
    [AllowNull]
    public AIMoveExecutor MoveExecutor { get; private set; }
    public AIMoveExecutor? MoveExecutorOrNull => MoveExecutor;
    public AIPlayerProcessPhase Phase { get; private set; }

    public float DefenseStrengthMultiplier { get; set; }

    // AI.pas:92
    public override void Dispose()
    {
        try
        {
            Reset();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }

        try
        {
            ActionsOrNull?.Dispose();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }

        Actions = null;
        try
        {
            MoveExecutorOrNull?.Dispose();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }

        MoveExecutor = null;
        base.Dispose();
    }

    // AI.pas:108
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        DefenseStrengthMultiplier = persister.Single("DefenseStrengthMultiplier", value: DefenseStrengthMultiplier);
    }

    // AI.pas:114
    public void ReleaseMapAfterChildren() => Deactivate();

    // AI.pas:143
    public int? UnitIndexToPriority(int unitIndex) => RosterTables.GetUnitIndexAIPriority(unitIndex, player: Player.PlayerIndex, relation: 0, engine: Engine);

    // AI.pas:148
    public void Reset()
    {
        Phase = AIPlayerProcessPhase.None;
        _actionIndex = -1;
        DeactivateAction();
        Actions.Clear();
    }

    // AI.pas:156
    public void SetupProcessPhase(AIPlayerProcessPhase phase)
    {
        Actions.Clear();
        for (int i = 0, last = Engine.StrategicMap.AIPlayerActionManager.Count - 1; i <= last; i++)
        {
            AIPlayerActionClass actionClass = Engine.StrategicMap.AIPlayerActionManager[i];
            if (actionClass.SupportedPhases.Contains(phase.ToFlag()))
            {
                AIPlayerAction action = actionClass.CreateInstance(null, holder: CreationHolder());
                if (action.Setup(this, phase))
                {
                    action.SetOwner(Actions);
                }
                else
                {
                    action.Dispose();
                }
            }
        }

        Phase = phase;
    }

    // AI.pas:176

    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and the property getter applies the single-cycle setting.")]
    private int _processCyclesMax;

    public int ProcessCyclesMax => !Player.SingleProcessCycle ? _processCyclesMax : 1;

    // AI.pas:182
    public void Activate(AIExecutor executor)
    {
        Reset();
        StrategicMap strategicMap = Engine.StrategicMap;
        DefenseStrengthMultiplier = strategicMap.Day < EarlyDefenseStrengthDays ? (float)(strategicMap.Day * AIPriorities.EarlyDayStrengthFraction) : 1;

        SetupProcessPhase(AIPlayerProcessPhase.Main);
        switch (Player.PlayerType)
        {
            case PlayerType.Cpu1:
                _processCyclesMax = 5;
                break;
            case PlayerType.Cpu2:
                _processCyclesMax = 7;
                break;
            case PlayerType.Cpu3:
                _processCyclesMax = 9;
                break;
            case PlayerType.Cpu4:
                _processCyclesMax = 9;
                break;
            case PlayerType.Cpu5:
                _processCyclesMax = 9;
                break;
            case PlayerType.Independent:
                _processCyclesMax = 3;
                break;
            case PlayerType.Human:
            case PlayerType.Free:
            default:
                break;
        }
    }

    // AI.pas:198
    public void Deactivate() => Reset();

    // AI.pas:203
    public GroupBehavior RollGroupBehavior()
    {
        Player player = Player;
        if (Player.PlayerIndex == PlayerId.Independent)
        {
            int random = Engine.StrategicMap.PortRandom(10);
            StrategicMapIndependentAIMode independentAIMode = Engine.StrategicMap.IndependentAIMode;
            return s_independentGroupBehaviorTable[(int)independentAIMode][random];
        }
        else
        {
            int random = Engine.StrategicMap.PortRandom(10);
            return s_player2GroupBehaviorTable[(int)player.Behavior][random];
        }
    }

    private readonly record struct PlayerPriority(PlayerId Player, int Priority);

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct SkirmishCandidate(Troop Troop, int Priority)
    {
        public bool Equals(SkirmishCandidate other)
            => throw new NotSupportedException("SkirmishCandidate does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("SkirmishCandidate does not support identity hashing on the game thread (issue 417).");
    }

    // AI.pas:213
    public void UpdateSkirmishGroups()
    {
        // GetGroups(i) is the enumerated group. EngineClass caches on every group, as the loop did.
        int skirmishCount = Player.AIGroups.Count(static group => group.EngineClass.ClassId == SkirmishAIGroup.ClassId);

        int wantedCount;
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day > SkirmishStartDayLimit)
        {
            wantedCount = Player.AIGroups.Count / SkirmishGroupsPerExistingGroup;
            if (wantedCount > SkirmishGroupLimit)
            {
                wantedCount = SkirmishGroupLimit;
            }

            if (wantedCount == 0 && (strategicMap.Day & SkirmishExtraGroupDayMask) == SkirmishExtraGroupDayMask)
            {
                wantedCount = 1;
            }
        }
        else
        {
            wantedCount = SkirmishFallbackGroupCount;
        }

        if (skirmishCount < wantedCount)
        {
            List<SkirmishCandidate> units = [];
            AIGroup? group;
            for (int i = Player.AIGroups.Count - 1; i >= 0; i--)
            {
                group = Player.AIGroups[i];
                if (group.TargetType != AIGroupTargetStatus.Execute && group.EngineClass.ClassId != FortifyAIGroup.ClassId && group.EngineClass.ClassId != SkirmishAIGroup.ClassId && group.EngineClass.ClassId != GuardAreaAIGroup.ClassId && group.EngineClass.ClassId != GuardAIGroup.ClassId && group.EngineClass.ClassId != TransportAIGroup.ClassId)
                {
                    int groupPriority = group.GetProcessPriority() * SkirmishPriorityFactor;
                    for (int j = group.Units.Count - 1; j >= 0; j--)
                    {
                        Troop? troop = group.Units[j];
                        if (troop is not Hero)
                        {
                            int unitPriority = troop.Moves;
                            if (troop.MoveTypes.Contains(MoveTypes.Flying))
                            {
                                unitPriority += 15;
                            }

                            units.Add(new SkirmishCandidate(troop, Priority: unitPriority + groupPriority));
                        }
                    }
                }
            }

            units.SortDelphiDescending(key: candidate => candidate.Priority);
            while (skirmishCount < wantedCount && units.Count != 0)
            {
                group = Engine.StrategicMap.AIGroupManager.CreateGroup(Player.PlayerIndex, relation: 0, behavior: GroupBehavior.Skirmish);
                SkirmishCandidate bestCandidate = units[0];
                _ = group.AddUnit(bestCandidate.Troop);
                skirmishCount += 1;
                units.RemoveAt(0);
            }
        }
    }

    // AI.pas:270
    // A throw in Activate leaves no current action. The cycle catches it in ActivateActionInCycle
    // (deviations.md section 27).
    public bool ActivateAction(int index)
    {
        DeactivateAction();
        _action = Actions[index];
        bool result = false;
        try
        {
            result = _action.Activate();
        }
        finally
        {
            if (!result)
            {
                _action = null;
            }
        }

        return result;
    }

    // AI.pas:278
    // A throw in Deactivate still clears the current action (deviations.md section 27).
    public void DeactivateAction()
    {
        AIPlayerAction? action = _action;
        if (action is not null)
        {
            try
            {
                action.Deactivate();
            }
            finally
            {
                _action = null;
            }
        }
    }

    // AI.pas:290
    // The original checks player status. Unknown is not cleared before appending.
    public void ListPeaceWarUnknownPlayers(List<PlayerId> peace, List<PlayerId> war, List<PlayerId> unknown)
    {
        peace.Clear();
        war.Clear();
        // A player of the map has his number.
        peace.Add(Player.PlayerIndex!.Value);
        StrategicMap strategicMap = Engine.StrategicMap;
        for (int playerNumber = 1, last = strategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            PlayerId otherPlayer = PlayerId.FromInt32(playerNumber);
            if (otherPlayer != Player.PlayerIndex)
            {
                if (strategicMap.Players[otherPlayer].Status == PlayerStatus.Playing)
                {
                    DiplomaticRelation relation = strategicMap.Players.GetDiplomaticRelation(Player.PlayerIndex, otherPlayer);
                    if (relation is DiplomaticRelation.Peace or DiplomaticRelation.Alliance)
                    {
                        peace.Add(otherPlayer);
                    }
                    else
                    {
                        if (relation == DiplomaticRelation.War)
                        {
                            war.Add(otherPlayer);
                        }
                        else
                        {
                            if (relation == DiplomaticRelation.Unknown)
                            {
                                if (Player.GetFirstDaySeen(otherPlayer) is not null)
                                {
                                    unknown.Add(otherPlayer);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    // AI.pas:311
    public void ListIdealPeaceWarPlayers(List<PlayerId> peace, List<PlayerId> war)
    {
        peace.Clear();
        war.Clear();
        List<PlayerPriority> priorities = [];
        // A player of the map has his number.
        priorities.Add(new PlayerPriority(Player.PlayerIndex!.Value, Priority: 999));
        for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
        {
            if (playerNumber != PlayerIdExtensions.ToOriginal(Player.PlayerIndex) && Engine.StrategicMap.Players[playerNumber].Status == PlayerStatus.Playing)
            {
                int priority = 0;
                StrategicMap strategicMap = Engine.StrategicMap;
                DiplomaticRelation relation = strategicMap.Players.GetDiplomaticRelation(Player.PlayerIndex, otherPlayer: PlayerId.FromOriginal((sbyte)playerNumber));
                Player? otherPlayer = strategicMap.Players[playerNumber];
                Player? ownPlayer = strategicMap.Players[Player.PlayerIndex];
                Status raceRelation = strategicMap.Races.GetRace(ownPlayer.PlayerRace).GetDefaultRaceRelation(otherPlayer.PlayerRace);
                DiplomaticAction? action = Player.DiplomaticActions.FindLastAction(DeclareWar.Kind, reaction: DiplomaticActionReaction.None, source: PlayerId.FromOriginal(playerNumber.TruncateToSByte()), target: Player.PlayerIndex, otherPlayerNumber: -1);
                if (action is not null)
                {
                    int days = Engine.StrategicMap.Day - action.Day;
                    if (days < IdealPeaceWarDayLimit)
                    {
                        priority = days + (priority - IdealPeaceWarDayLimit);
                    }
                }

                switch (raceRelation)
                {
                    case Status.Hostile:
                    case Status.Wary:
                        priority += 0;
                        break;
                    case Status.Neutral:
                        priority += 10;
                        break;
                    case Status.Polite:
                    case Status.Friendly:
                        priority += 20;
                        break;
                    default:
                        break;
                }

                if (relation == DiplomaticRelation.Alliance)
                {
                    priority += 50;
                }
                else
                {
                    if (relation == DiplomaticRelation.Peace)
                    {
                        priority += 15;
                    }
                }

                if (Engine.StrategicMap.Players[playerNumber].PlayerType == PlayerType.Human && Player.PlayerType is PlayerType.Cpu3 or PlayerType.Cpu4 or PlayerType.Cpu5)
                {
                    priority -= 5;
                }

                priorities.Add(new PlayerPriority(PlayerId.FromInt32(playerNumber), Priority: priority));
            }
        }

        priorities.SortDelphiDescending(key: playerPriority => playerPriority.Priority);
        // The first half, in stored order. Add appends into the list.
        foreach (PlayerPriority playerPriority in priorities.Take(priorities.Count / 2))
        {
            peace.Add(playerPriority.Player);
        }

        // The second half from the end, so the higher index is added first.
        foreach (PlayerPriority playerPriority in Enumerable.Reverse(priorities).Take(priorities.Count / 2))
        {
            war.Add(playerPriority.Player);
        }

        if ((priorities.Count & 1) != 0)
        {
            PlayerId middlePlayer = priorities[priorities.Count / 2].Player;
            // { The middle player relation is evaluated directly below. }
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            Player? otherPlayer = engineStrategicMap.Players[middlePlayer];
            Player? ownPlayer = engineStrategicMap.Players[Player.PlayerIndex];
            Status defaultRaceRelation = engineStrategicMap.Races.GetRace(ownPlayer.PlayerRace).GetDefaultRaceRelation(otherPlayer.PlayerRace);
            (defaultRaceRelation is Status.Hostile or Status.Wary ? war : peace).Add(middlePlayer);
        }
    }

    // AI.pas:375
    public bool CanOfferPeace(PlayerId? player)
    {
        bool result;
        if (!(Player.DiplomaticRelations.GetHistory(player).GetRelationOnDay(0) == DiplomaticRelation.War && Player.DiplomaticRelations.GetDiplomaticRelation(player) == DiplomaticRelation.War))
        {
            List<PlayerId> idealPeace = [];
            List<PlayerId> idealWar = [];
            List<PlayerId> peace = [];
            List<PlayerId> war = [];
            List<PlayerId> unknown = [];
            ListPeaceWarUnknownPlayers(peace, war, unknown);
            ListIdealPeaceWarPlayers(idealPeace, war: idealWar);
            // No list holds the none value.
            PlayerId otherId = player ?? PlayerId.FromInt32(PlayerId.NoneValue);
            _ = war.Remove(otherId);
            _ = unknown.Remove(otherId);
            _ = peace.Remove(otherId);
            int peaceCount = peace.Count;
            int warCount = war.Count;
            int peaceIndex = idealPeace.IndexOf(otherId);
            int warIndex = idealWar.IndexOf(otherId);
            foreach (PlayerId unknownPlayer in unknown)
            {
                int index = idealPeace.IndexOf(unknownPlayer);
                if (index != -1)
                {
                    if (peaceIndex == -1 || index < peaceIndex)
                    {
                        peaceCount += 1;
                    }
                    else
                    {
                        warCount += 1;
                    }
                }

                index = idealWar.IndexOf(unknownPlayer);
                if (index != -1)
                {
                    if (warIndex == -1 || index < warIndex)
                    {
                        warCount += 1;
                    }
                    else
                    {
                        peaceCount += 1;
                    }
                }
            }

            result = !(peaceCount > warCount && !(warCount == 0 && peaceCount == 1 && Engine.StrategicMap.Players.ActivePlayers.Count > 2));
            if (Player.PlayerType is PlayerType.Cpu3 or PlayerType.Cpu4 or PlayerType.Cpu5)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                Player? otherPlayer = strategicMap.Players[(sbyte)PlayerIdExtensions.ToOriginal(player)];
                Player? ownPlayer = strategicMap.Players[Player.PlayerIndex];
                Status defaultRaceRelation = strategicMap.Races.GetRace(ownPlayer.PlayerRace).GetDefaultRaceRelation(otherPlayer.PlayerRace);
                if (defaultRaceRelation is Status.Hostile or Status.Wary)
                {
                    result = false;
                }
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // AI.pas:426
    public bool CanDeclareWar(PlayerId? player)
    {
        bool result;
        if (!(Player.DiplomaticRelations.GetHistory(player).GetRelationOnDay(0) == DiplomaticRelation.Peace && Player.DiplomaticRelations.GetDiplomaticRelation(player) == DiplomaticRelation.Peace))
        {
            List<PlayerId> idealPeace = [];
            List<PlayerId> idealWar = [];
            List<PlayerId> peace = [];
            List<PlayerId> war = [];
            List<PlayerId> unknown = [];
            ListPeaceWarUnknownPlayers(peace, war, unknown);
            ListIdealPeaceWarPlayers(idealPeace, war: idealWar);
            // No list holds the none value.
            PlayerId otherId = player ?? PlayerId.FromInt32(PlayerId.NoneValue);
            _ = peace.Remove(otherId);
            _ = unknown.Remove(otherId);
            _ = war.Remove(otherId);
            int peaceCount = peace.Count;
            int warCount = war.Count;
            int peaceIndex = idealPeace.IndexOf(otherId);
            int warIndex = idealWar.IndexOf(otherId);
            foreach (PlayerId unknownPlayer in unknown)
            {
                int index = idealPeace.IndexOf(unknownPlayer);
                if (index != -1)
                {
                    if (peaceIndex == -1 || index < peaceIndex)
                    {
                        peaceCount += 1;
                    }
                    else
                    {
                        warCount += 1;
                    }
                }

                index = idealWar.IndexOf(unknownPlayer);
                if (index != -1)
                {
                    if (warIndex == -1 || index < warIndex)
                    {
                        warCount += 1;
                    }
                    else
                    {
                        peaceCount += 1;
                    }
                }
            }

            result = !(warCount > peaceCount && Player.DiplomaticRelations.GetHistory(player).GetRelationOnDay(0) != DiplomaticRelation.War);
        }
        else
        {
            return false;
        }

        return result;
    }

    // AI.pas:472
    public bool CanProposeAlliance(PlayerId? player)
    {
        bool result;
        if (CanOfferPeace(player) && Player.DiplomaticRelations.GetDiplomaticRelation(player) == DiplomaticRelation.Peace)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            result = strategicMap.Day > AllianceProposalStartDayLimit;
            int lastModifiedOnDay = Player.DiplomaticRelations.GetHistory(player).LastModifiedOnDay;
            if (strategicMap.Day - lastModifiedOnDay < AllianceProposalCooldownDays)
            {
                result = false;
            }

            Player? otherPlayer = strategicMap.Players[(sbyte)PlayerIdExtensions.ToOriginal(player)];
            Player? ownPlayer = strategicMap.Players[Player.PlayerIndex];
            Status defaultRaceRelation = strategicMap.Races.GetRace(ownPlayer.PlayerRace).GetDefaultRaceRelation(otherPlayer.PlayerRace);
            if (defaultRaceRelation is Status.Hostile or Status.Wary)
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    private static readonly ImmutableArray<ImmutableArray<GroupBehavior>> s_player2GroupBehaviorTable = [[GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal, GroupBehavior.Normal], [GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive, GroupBehavior.Aggressive], [GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive, GroupBehavior.Defensive], [GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand, GroupBehavior.Expand], [GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch, GroupBehavior.Scorch]];
    private static readonly ImmutableArray<ImmutableArray<GroupBehavior>> s_independentGroupBehaviorTable = [[GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive], [GroupBehavior.Patrol, GroupBehavior.Scout, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive], [GroupBehavior.Patrol, GroupBehavior.Patrol, GroupBehavior.Scout, GroupBehavior.Scout, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive], [GroupBehavior.Patrol, GroupBehavior.Patrol, GroupBehavior.Scout, GroupBehavior.Scout, GroupBehavior.Suicidal, GroupBehavior.Suicidal, GroupBehavior.Raid, GroupBehavior.Passive, GroupBehavior.Passive, GroupBehavior.Passive]];
}
